using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using MutationHarness.Adapters.StrykerDotNet;
using MutationHarness.Normalizer;
using MutationHarness.Store;

namespace MutationHarness.NativeQualification;

/// <summary>
/// Native report normalization and independent reconciliation pipeline.
///
/// This exists because the distributable package (`Penghou.MutationHarness.Tool`)
/// previously advertised `normalize`/`reconcile`/`verify` while returning an
/// explicit incomplete state: the engine's normalizer was implemented but never
/// reachable by a consumer holding only the package. A consumer can now take a
/// raw native report produced by a real engine execution, normalize it, and
/// independently reconcile it, without any Penghou source checkout.
///
/// Integrity contract:
///  - the population is derived from per-mutant records, never from a summary block;
///  - reconciliation recomputes the population from the RAW report using a parser
///    that does not reuse the production normalizer, and compares the two readings;
///  - disagreement, unknown status, missing report or hash mismatch fails closed.
/// </summary>
public static class NativeReportPipeline
{
    /// <summary>Engine identifiers this pipeline can read.</summary>
    public const string EngineStrykerDotNet = "stryker-dotnet";
    public const string EngineStrykerJs = "stryker-js";
    public const string EngineCargoMutants = "cargo-mutants";

    private static readonly JsonSerializerOptions RecordOptions = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    /// <summary>
    /// Identifies which engine produced a report file, or returns null when the
    /// shape is unrecognised (never guesses).
    ///
    /// Both Stryker engines emit the standard mutation-testing report schema, so
    /// the discriminator is the report's own <c>framework.name</c> field:
    /// StrykerJS writes it, Stryker.NET 4.x does not. An engine identity is read
    /// from the report, never assumed from the file name.
    /// </summary>
    public static string? DetectEngine(string reportPath)
    {
        if (!File.Exists(reportPath))
            throw new FileNotFoundException($"native report not found: {reportPath}", reportPath);

        using var doc = JsonDocument.Parse(File.ReadAllText(reportPath));
        var root = doc.RootElement;

        // cargo-mutants evidence pair: mutants.json is an ARRAY of descriptors.
        if (root.ValueKind == JsonValueKind.Array)
        {
            if (root.GetArrayLength() == 0) return null;
            var first = root[0];
            return first.ValueKind == JsonValueKind.Object &&
                   first.TryGetProperty("file", out _) &&
                   first.TryGetProperty("replacement", out _)
                ? EngineCargoMutants
                : null;
        }

        if (root.ValueKind != JsonValueKind.Object)
            return null;

        if (!HasMutantTree(root))
        {
            // outcomes.json carries an outcomes array plus the engine's own summary counts.
            if (root.TryGetProperty("outcomes", out var cargoOutcomes) &&
                cargoOutcomes.ValueKind == JsonValueKind.Array)
            {
                return EngineCargoMutants;
            }

            return null;
        }

        var framework = root.TryGetProperty("framework", out var fw) &&
                        fw.ValueKind == JsonValueKind.Object &&
                        fw.TryGetProperty("name", out var nameEl)
            ? nameEl.GetString() ?? string.Empty
            : string.Empty;

        return framework.ToLowerInvariant() switch
        {
            "strykerjs" => EngineStrykerJs,
            _ => EngineStrykerDotNet
        };
    }

    /// <summary>Engine version as reported by the engine itself, when present.</summary>
    public static string DetectEngineVersion(string reportPath, string fallback)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(reportPath));
        var root = doc.RootElement;

        var version = root.TryGetProperty("framework", out var fw) &&
                      fw.ValueKind == JsonValueKind.Object &&
                      fw.TryGetProperty("version", out var vEl)
            ? vEl.GetString()
            : null;

        return string.IsNullOrWhiteSpace(version) ? fallback : version!;
    }

    private static bool HasMutantTree(JsonElement root)
    {
        if (!root.TryGetProperty("files", out var files) ||
            files.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        foreach (var file in files.EnumerateObject())
        {
            if (file.Value.ValueKind == JsonValueKind.Object &&
                file.Value.TryGetProperty("mutants", out var mutants) &&
                mutants.ValueKind == JsonValueKind.Array)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Normalizes a genuine native report into the canonical record. The engine
    /// is identified from the report itself; an unrecognised report fails closed.
    /// </summary>
    public static NormalizedMutationResult NormalizeNativeReport(
        string reportPath, string campaignId, string configHash)
    {
        var engine = DetectEngine(reportPath) ?? throw new InvalidOperationException(
            $"report '{reportPath}' is not a recognised native mutation report; " +
            "unsupported inputs must fail closed");

        return engine switch
        {
            EngineStrykerDotNet => NormalizeStrykerReport(reportPath, campaignId, configHash),
            EngineStrykerJs => NormalizeStrykerJsReport(reportPath, campaignId, configHash),
            EngineCargoMutants => NormalizeCargoMutantsReport(reportPath, campaignId, configHash),
            _ => throw new InvalidOperationException(
                $"engine '{engine}' has no normalizer in this harness version; " +
                "an unsupported engine must never be normalized into a measurement")
        };
    }

    /// <summary>
    /// Normalizes a genuine cargo-mutants outcomes report. The mutant descriptors
    /// (mutants.json) are optional for normalization and required for
    /// <see cref="ReconcileEngine"/>, because the independent witness derives the
    /// population from them.
    /// </summary>
    public static NormalizedMutationResult NormalizeCargoMutantsReport(
        string outcomesReportPath, string campaignId, string configHash)
    {
        var engine = DetectEngine(outcomesReportPath);
        if (engine != EngineCargoMutants)
        {
            throw new InvalidOperationException(
                $"report '{outcomesReportPath}' is not a recognised cargo-mutants outcomes report " +
                $"(detected: {engine ?? "unrecognised"}); unsupported inputs must fail closed");
        }

        using var doc = JsonDocument.Parse(File.ReadAllText(outcomesReportPath));
        var cargoResult = Adapters.CargoMutants.CargoMutantsResult.FromJsonReport(doc.RootElement, "25.0.0");

        cargoResult.Artifacts = new Adapters.MutationArtifacts
        {
            RawReportPath = Path.GetFullPath(outcomesReportPath)
        };
        cargoResult.EvidenceHashes = new Adapters.EvidenceHashes
        {
            RawReportSha256 = ComputeSha256(outcomesReportPath)
        };

        return new MutationResultNormalizer().Normalize(cargoResult, campaignId, configHash);
    }

    /// <summary>
    /// Independently reconciles a normalized record against the raw evidence of the
    /// engine that produced it, using the engine's shipped witness.
    /// </summary>
    public static NativeReconciliation ReconcileEngine(
        string normalizedRecordPath, string? rawReportPath, string? cargoMutantsPath = null)
    {
        if (cargoMutantsPath is null)
        {
            return Reconcile(normalizedRecordPath, rawReportPath);
        }

        // cargo-mutants evidence is a PAIR: outcomes.json (results) and mutants.json
        // (population descriptors). The witness needs both.
        var findings = new List<string>();
        var record = ReadNormalizedRecord(normalizedRecordPath);
        var population = record.Population ?? throw new InvalidOperationException(
            "normalized record has no population");

        // 1. Self-consistency of the normalized record.
        var inner = Reconcile(normalizedRecordPath, rawReportPath: null);
        findings.AddRange(inner.Findings);

        // 2. Independent re-derivation by the cargo witness.
        var outcomesPath = rawReportPath ?? cargoMutantsPath;
        var witness = CargoMutantsIndependentWitness.Reconcile(cargoMutantsPath, outcomesPath);
        var (killed, survived, timedOut, compileError) = witness.CanonicalCounts();

        if (witness.TotalGenerated != population.TotalGenerated)
            findings.Add($"cargo witness total {witness.TotalGenerated} != normalized total {population.TotalGenerated}");
        if (killed != population.Killed)
            findings.Add($"cargo witness caught {killed} != normalized killed {population.Killed}");
        if (survived != population.Survived)
            findings.Add($"cargo witness missed {survived} != normalized survived {population.Survived}");
        if (timedOut != population.TimedOut)
            findings.Add($"cargo witness timeout {timedOut} != normalized timed-out {population.TimedOut}");
        if (compileError != population.CompileError)
            findings.Add($"cargo witness unviable {compileError} != normalized compile-error {population.CompileError}");

        var denominator = killed + survived;
        var recomputedDkr = denominator > 0 ? (double)killed / denominator : 0.0;

        return new NativeReconciliation
        {
            Reconciled = findings.Count == 0,
            Findings = findings,
            RecomputedDenominator = denominator,
            RecomputedDkr = recomputedDkr,
            Witness = new WitnessSummary
            {
                Total = witness.TotalGenerated,
                Killed = killed,
                Survived = survived,
                TimedOut = timedOut,
                CompileError = compileError,
                DkrDenominator = denominator
            }
        };
    }

    /// <summary>
    /// Normalizes a genuine Stryker.NET native report into the canonical record.
    /// </summary>
    public static NormalizedMutationResult NormalizeStrykerReport(
        string reportPath, string campaignId, string configHash)
    {
        var engine = DetectEngine(reportPath);
        if (engine != EngineStrykerDotNet)
        {
            throw new InvalidOperationException(
                $"report '{reportPath}' is not a recognised Stryker.NET native report " +
                $"(detected: {engine ?? "unrecognised"}); unsupported inputs must fail closed");
        }

        using var doc = JsonDocument.Parse(File.ReadAllText(reportPath));
        var version = DetectEngineVersion(reportPath, "4.2.0");
        var result = StrykerDotNetResult.FromJsonReport(doc.RootElement, version);

        result.Artifacts = new Adapters.MutationArtifacts { RawReportPath = Path.GetFullPath(reportPath) };
        result.EvidenceHashes = new Adapters.EvidenceHashes { RawReportSha256 = ComputeSha256(reportPath) };

        return new MutationResultNormalizer().Normalize(result, campaignId, configHash);
    }

    /// <summary>
    /// Normalizes a genuine StrykerJS native report into the canonical record.
    /// </summary>
    public static NormalizedMutationResult NormalizeStrykerJsReport(
        string reportPath, string campaignId, string configHash)
    {
        var engine = DetectEngine(reportPath);
        if (engine != EngineStrykerJs)
        {
            throw new InvalidOperationException(
                $"report '{reportPath}' is not a recognised StrykerJS native report " +
                $"(detected: {engine ?? "unrecognised"}); unsupported inputs must fail closed");
        }

        using var doc = JsonDocument.Parse(File.ReadAllText(reportPath));
        var version = DetectEngineVersion(reportPath, "unknown");
        var jsResult = Adapters.StrykerJS.StrykerJSResult.FromJsonReport(doc.RootElement, version);

        var result = new MutationResultNormalizer().Normalize(jsResult, campaignId, configHash);

        result.Artifacts = new MutationArtifacts { RawReportPath = Path.GetFullPath(reportPath) };
        result.EvidenceHashes = new EvidenceHashes { RawReportSha256 = ComputeSha256(reportPath) };

        return result;
    }

    /// <summary>
    /// Writes a normalized record that can be reconciled later, including the
    /// raw-report identity so reconciliation can prove it is reading the same
    /// artifact that was normalized.
    /// </summary>
    public static void WriteNormalizedRecord(
        NormalizedMutationResult result, string rawReportPath, string outputPath)
    {
        var record = NormalizedRecordFile.From(result, rawReportPath);
        var json = JsonSerializer.Serialize(record, RecordOptions);
        File.WriteAllText(outputPath, json);
    }

    /// <summary>
    /// Reads a previously written normalized record. Fails closed on a record
    /// that does not carry the mandatory population fields.
    /// </summary>
    public static NormalizedRecordFile ReadNormalizedRecord(string recordPath)
    {
        if (!File.Exists(recordPath))
            throw new FileNotFoundException($"normalized record not found: {recordPath}", recordPath);

        var record = JsonSerializer.Deserialize<NormalizedRecordFile>(
            File.ReadAllText(recordPath), RecordOptions)
            ?? throw new InvalidOperationException($"normalized record is empty: {recordPath}");

        record.Validate();
        return record;
    }

    /// <summary>
    /// Independently reconciles a normalized record.
    ///
    /// Every published ratio is recomputed from the record's own population, and
    /// — when the raw report is supplied — the population is re-derived from the
    /// raw artifact by <see cref="StrykerIndependentWitness"/>, which does not
    /// reuse the production normalizer. Any disagreement is a detected defect.
    /// </summary>
    public static NativeReconciliation Reconcile(
        string normalizedRecordPath, string? rawReportPath = null)
    {
        var findings = new List<string>();
        var record = ReadNormalizedRecord(normalizedRecordPath);
        var population = record.Population ?? throw new InvalidOperationException(
            "normalized record has no population");

        // 1. Denominator integrity.
        var expectedDenominator = population.Killed + population.Survived;
        if (record.Denominator != expectedDenominator)
        {
            findings.Add(
                $"recorded denominator {record.Denominator} != recomputed " +
                $"killed+survived {expectedDenominator}");
        }

        // 2. Every population member must be classified.
        var classified = population.Killed + population.Survived + population.Excluded +
                         population.NoCoverage + population.CompileError + population.TimedOut +
                         population.RuntimeError + population.Cancelled +
                         population.EquivalentSuspected + population.EquivalentProven +
                         population.Unknown;
        if (classified != population.TotalGenerated)
        {
            findings.Add(
                $"classified outcomes {classified} != total generated {population.TotalGenerated}; " +
                "population members must not be silently lost");
        }

        // 3. DKR must be recomputable from the population.
        var recomputedDkr = expectedDenominator > 0
            ? (double)population.Killed / expectedDenominator
            : 0.0;
        var publishedDkr = record.Scores?.Dkr ?? 0.0;
        if (Math.Abs(publishedDkr - recomputedDkr) > 1e-9)
        {
            findings.Add(
                $"published DKR {publishedDkr} != recomputed {recomputedDkr}");
        }

        // 4. Native score must be recomputable from the native formula.
        if (!string.IsNullOrWhiteSpace(record.NativeScoreFormula) &&
            record.NativeScoreFormula.Contains("Killed / TotalMutants", StringComparison.Ordinal) &&
            population.TotalGenerated > 0)
        {
            var recomputedNative = Math.Round(100.0 * population.Killed / population.TotalGenerated, 2);
            if (Math.Abs(record.NativeScore - recomputedNative) > 0.01)
            {
                findings.Add(
                    $"published native score {record.NativeScore} != recomputed {recomputedNative}");
            }
        }

        // 5. Independent re-derivation from the raw artifact.
        WitnessPopulation? witness = null;
        if (!string.IsNullOrWhiteSpace(rawReportPath))
        {
            if (!File.Exists(rawReportPath))
            {
                findings.Add($"raw report referenced for reconciliation does not exist: {rawReportPath}");
            }
            else
            {
                witness = StrykerIndependentWitness.Reconcile(rawReportPath);

                if (witness.Total != population.TotalGenerated)
                    findings.Add($"witness total {witness.Total} != normalized total {population.TotalGenerated}");
                if (witness.Killed != population.Killed)
                    findings.Add($"witness killed {witness.Killed} != normalized killed {population.Killed}");
                if (witness.Survived != population.Survived)
                    findings.Add($"witness survived {witness.Survived} != normalized survived {population.Survived}");
                if (witness.Excluded != population.Excluded)
                    findings.Add($"witness excluded {witness.Excluded} != normalized excluded {population.Excluded}");
                if (witness.NoCoverage != population.NoCoverage)
                    findings.Add($"witness no-coverage {witness.NoCoverage} != normalized no-coverage {population.NoCoverage}");
                if (witness.CompileError != population.CompileError)
                    findings.Add($"witness compile-error {witness.CompileError} != normalized compile-error {population.CompileError}");
                if (witness.TimedOut != population.TimedOut)
                    findings.Add($"witness timed-out {witness.TimedOut} != normalized timed-out {population.TimedOut}");

                var actualHash = ComputeSha256(rawReportPath);
                if (!string.Equals(record.RawReportSha256, actualHash, StringComparison.OrdinalIgnoreCase))
                {
                    findings.Add(
                        "raw report SHA-256 does not match the hash recorded at normalization; " +
                        "the reconciled artifact is not the artifact that was normalized");
                }
            }
        }

        return new NativeReconciliation
        {
            Reconciled = findings.Count == 0,
            Findings = findings,
            RecomputedDenominator = expectedDenominator,
            RecomputedDkr = recomputedDkr,
            Witness = witness is null ? null : new WitnessSummary
            {
                Total = witness.Total,
                Killed = witness.Killed,
                Survived = witness.Survived,
                Excluded = witness.Excluded,
                NoCoverage = witness.NoCoverage,
                CompileError = witness.CompileError,
                TimedOut = witness.TimedOut,
                DkrDenominator = witness.DkrDenominator
            }
        };
    }

    /// <summary>
    /// Writes a SHA-256 evidence manifest over the normalized record and raw
    /// report, and returns it.
    /// </summary>
    public static string SealEvidence(
        string campaignId, string projectId, string normalizedRecordPath, string rawReportPath)
    {
        var result = ReadNormalizedRecord(normalizedRecordPath);
        var store = new EvidenceStore();
        var manifest = store.StoreAsync(
            campaignId,
            projectId,
            ToResult(result, rawReportPath),
            Path.GetDirectoryName(Path.GetFullPath(rawReportPath)) ?? ".",
            CancellationToken.None).GetAwaiter().GetResult();

        return JsonSerializer.Serialize(manifest, RecordOptions);
    }

    /// <summary>
    /// Verifies a sealed manifest against the files on disk.
    /// </summary>
    public static bool VerifyEvidence(string manifestPath)
    {
        var store = new EvidenceStore();
        return store.VerifyManifestAsync(manifestPath, CancellationToken.None).GetAwaiter().GetResult();
    }

    private static NormalizedMutationResult ToResult(NormalizedRecordFile record, string rawReportPath)
    {
        return new NormalizedMutationResult
        {
            CampaignId = record.CampaignId ?? string.Empty,
            Tool = record.Tool ?? string.Empty,
            ToolVersion = record.ToolVersion ?? string.Empty,
            Population = record.Population ?? new Population(),
            Scores = record.Scores ?? new CanonicalScores(),
            Denominator = record.Denominator,
            NativeScore = record.NativeScore,
            NativeScoreFormula = record.NativeScoreFormula ?? string.Empty,
            UnresolvedCount = record.Population?.UnresolvedCount ?? 0,
            ConfigurationIdentity = record.ConfigurationIdentity ?? string.Empty,
            Artifacts = new MutationArtifacts { RawReportPath = rawReportPath },
            EvidenceHashes = new EvidenceHashes { RawReportSha256 = record.RawReportSha256 ?? string.Empty }
        };
    }

    /// <summary>
    /// SHA-256 of a file, uppercase hex — the same form used by the sealed
    /// evidence manifests, so hashes are directly comparable across artifacts.
    /// </summary>
    public static string ComputeSha256(string path)
    {
        using var stream = File.OpenRead(path);
        var hash = SHA256.HashData(stream);
        var sb = new StringBuilder(hash.Length * 2);
        foreach (var b in hash)
        {
            sb.Append(b.ToString("X2"));
        }
        return sb.ToString();
    }
}

/// <summary>Outcome of an independent reconciliation.</summary>
public sealed class NativeReconciliation
{
    [JsonPropertyName("reconciled")]
    public bool Reconciled { get; set; }

    [JsonPropertyName("findings")]
    public List<string> Findings { get; set; } = new();

    [JsonPropertyName("recomputedDenominator")]
    public int RecomputedDenominator { get; set; }

    [JsonPropertyName("recomputedDkr")]
    public double RecomputedDkr { get; set; }

    [JsonPropertyName("witness")]
    public WitnessSummary? Witness { get; set; }
}

/// <summary>Independent witness reading of the raw artifact.</summary>
public sealed class WitnessSummary
{
    [JsonPropertyName("total")] public int Total { get; set; }
    [JsonPropertyName("killed")] public int Killed { get; set; }
    [JsonPropertyName("survived")] public int Survived { get; set; }
    [JsonPropertyName("excluded")] public int Excluded { get; set; }
    [JsonPropertyName("noCoverage")] public int NoCoverage { get; set; }
    [JsonPropertyName("compileError")] public int CompileError { get; set; }
    [JsonPropertyName("timedOut")] public int TimedOut { get; set; }
    [JsonPropertyName("dkrDenominator")] public int DkrDenominator { get; set; }
}

/// <summary>
/// Stable on-disk form of a normalized record. Explicit JSON names keep the
/// record readable by other tools and by later harness versions.
/// </summary>
public sealed class NormalizedRecordFile
{
    [JsonPropertyName("schemaVersion")]
    public string SchemaVersion { get; set; } = "1.0.0";

    [JsonPropertyName("campaignId")]
    public string? CampaignId { get; set; }

    [JsonPropertyName("tool")]
    public string? Tool { get; set; }

    [JsonPropertyName("toolVersion")]
    public string? ToolVersion { get; set; }

    [JsonPropertyName("population")]
    public Population? Population { get; set; }

    [JsonPropertyName("scores")]
    public CanonicalScores? Scores { get; set; }

    [JsonPropertyName("denominator")]
    public int Denominator { get; set; }

    [JsonPropertyName("nativeScore")]
    public double NativeScore { get; set; }

    [JsonPropertyName("nativeScoreFormula")]
    public string? NativeScoreFormula { get; set; }

    [JsonPropertyName("unresolvedCount")]
    public int UnresolvedCount { get; set; }

    [JsonPropertyName("configurationIdentity")]
    public string? ConfigurationIdentity { get; set; }

    [JsonPropertyName("rawReportPath")]
    public string? RawReportPath { get; set; }

    [JsonPropertyName("rawReportSha256")]
    public string? RawReportSha256 { get; set; }

    public static NormalizedRecordFile From(NormalizedMutationResult result, string rawReportPath)
    {
        return new NormalizedRecordFile
        {
            CampaignId = result.CampaignId,
            Tool = result.Tool,
            ToolVersion = result.ToolVersion,
            Population = result.Population,
            Scores = result.Scores,
            Denominator = result.Denominator,
            NativeScore = result.NativeScore,
            NativeScoreFormula = result.NativeScoreFormula,
            UnresolvedCount = result.UnresolvedCount,
            ConfigurationIdentity = result.ConfigurationIdentity,
            RawReportPath = Path.GetFullPath(rawReportPath),
            RawReportSha256 = result.EvidenceHashes?.RawReportSha256 ?? string.Empty
        };
    }

    /// <summary>Fails closed on a record missing mandatory measurement fields.</summary>
    public void Validate()
    {
        if (Population is null)
            throw new InvalidOperationException("normalized record has no population");
        if (Scores is null)
            throw new InvalidOperationException("normalized record has no scores");
        if (string.IsNullOrWhiteSpace(Tool))
            throw new InvalidOperationException("normalized record does not identify its engine");
        if (string.IsNullOrWhiteSpace(RawReportSha256))
            throw new InvalidOperationException(
                "normalized record does not carry the raw report hash; its provenance cannot be verified");
    }
}