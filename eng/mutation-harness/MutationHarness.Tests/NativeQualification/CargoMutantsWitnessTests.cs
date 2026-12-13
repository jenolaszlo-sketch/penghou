using System.Text.Json;
using FluentAssertions;
using MutationHarness.NativeQualification;
using Xunit;

namespace MutationHarness.Tests.NativeQualification;

/// <summary>
/// Independent cargo-mutants witness qualification (PENGHOU-MUTATION-DISTRIBUTION-01, Phase B).
///
/// Evidence is a genuine cargo-mutants 25.0.0 pair: mutants.json (22 descriptors)
/// and outcomes.json (1 Baseline + 22 outcomes, 19 caught, 3 missed). Both are
/// preserved in the repository and are NEVER modified: every negative control
/// writes a mutated copy to a temporary file, asserts the copy really differs,
/// and asserts deterministic detection. A control that passed because the
/// mutation never landed would be a false pass, which is why AssertDiffers
/// exists and every negative control calls it.
/// </summary>
public sealed class CargoMutantsWitnessTests
{
    private static string EvidenceDir
    {
        get
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir is not null)
            {
                var candidate = Path.Combine(dir.FullName, "eng", "mutation-harness", "NativeQualification", "evidence");
                if (Directory.Exists(candidate))
                {
                    return candidate;
                }
                dir = dir.Parent;
            }

            return Path.Combine(AppContext.BaseDirectory, "..", "..", "..",
                "eng", "mutation-harness", "NativeQualification", "evidence");
        }
    }

    private static string MutantsPath => Path.Combine(EvidenceDir, "native-cargo-mutants-49022316719.json");
    private static string OutcomesPath => Path.Combine(EvidenceDir, "native-cargo-outcomes-49022316719.json");

    private void RequireEvidence()
    {
        if (!File.Exists(MutantsPath) || !File.Exists(OutcomesPath))
        {
            throw new InvalidOperationException(
                $"the genuine cargo-mutants evidence pair must be present ({MutantsPath}, {OutcomesPath}); " +
                "witness qualification cannot be claimed against synthetic data");
        }
    }

    // =========================================================== POSITIVE

    [Fact]
    public void P1_GenuinePair_PopulationIsIndependentlyDerived()
    {
        RequireEvidence();

        var w = CargoMutantsIndependentWitness.Reconcile(MutantsPath, OutcomesPath);

        w.TotalGenerated.Should().Be(22);
        w.Caught.Should().Be(19);
        w.Missed.Should().Be(3);
        w.TimedOut.Should().Be(0);
        w.Unviable.Should().Be(0);
        w.Baseline.Should().Be(1, "the unmutated control run is not a population member");
        w.DefinitiveKillRatio.Should().BeApproximately(19.0 / 22.0, 1e-9);
    }

    [Fact]
    public void P2_GenuinePair_NativeVocabularyIsPreserved()
    {
        RequireEvidence();

        var w = CargoMutantsIndependentWitness.Reconcile(MutantsPath, OutcomesPath);

        w.NativeSummaries.Should().Contain("CaughtMutant");
        w.NativeSummaries.Should().Contain("MissedMutant");
        w.NativeSummaries.Should().NotContain("Killed");
        w.NativeSummaries.Should().NotContain("Survived");
    }

    [Fact]
    public void P3_GenuinePair_StrictMetricTreatsEveryUncaughtMutantAsUndetected()
    {
        RequireEvidence();

        var w = CargoMutantsIndependentWitness.Reconcile(MutantsPath, OutcomesPath);

        w.StrictEffectiveness.Should().BeApproximately(19.0 / 22.0, 1e-9);
        w.Caught.Should().BeLessThan(w.TotalGenerated);
    }

    [Fact]
    public void P4_GenuinePair_EveryGeneratedMutantHasExactlyOneOutcome()
    {
        RequireEvidence();

        var w = CargoMutantsIndependentWitness.Reconcile(MutantsPath, OutcomesPath);

        (w.Caught + w.Missed + w.TimedOut + w.Unviable).Should().Be(w.TotalGenerated);
        w.Mutants.Should().HaveCount(22);
    }

    // ==================================================== NEGATIVE CONTROLS

    [Fact]
    public void NC01_MissingMutantsArtifact_FailsClosed()
    {
        RequireEvidence();
        var missing = TempPath();

        var act = () => CargoMutantsIndependentWitness.Reconcile(missing, OutcomesPath);
        act.Should().Throw<FileNotFoundException>();
    }

    [Fact]
    public void NC02_MissingOutcomesArtifact_FailsClosed()
    {
        RequireEvidence();
        var missing = TempPath();

        var act = () => CargoMutantsIndependentWitness.Reconcile(MutantsPath, missing);
        act.Should().Throw<FileNotFoundException>();
    }

    [Fact]
    public void NC03_TruncatedReport_FailsClosed()
    {
        RequireEvidence();

        var path = TempPath();
        File.WriteAllText(path, File.ReadAllText(OutcomesPath)[..(File.ReadAllText(OutcomesPath).Length / 2)]);
        AssertDiffers(path);

        var act = () => CargoMutantsIndependentWitness.Reconcile(MutantsPath, path);
        act.Should().Throw<InvalidOperationException>(
            "truncated evidence must fail closed rather than reconcile partially");
    }

    [Fact]
    public void NC04_UnknownNativeStatus_FailsClosed()
    {
        RequireEvidence();

        var path = MutatedOutcomes(ReplaceFirstMutantSummary, "CargoDidSomethingUnexpected");
        AssertDiffers(path);

        var act = () => CargoMutantsIndependentWitness.Reconcile(MutantsPath, path);
        act.Should().Throw<InvalidOperationException>(
            "an unknown native status must never be coerced into a classification");
    }

    [Fact]
    public void NC05_DuplicateOutcomeForOneMutant_FailsClosed()
    {
        RequireEvidence();

        var path = MutatedOutcomes(DuplicateFirstMutantOutcome);
        AssertDiffers(path);

        var act = () => CargoMutantsIndependentWitness.Reconcile(MutantsPath, path);
        act.Should().Throw<InvalidOperationException>(
            "one terminal disposition per mutant is mandatory");
    }

    [Fact]
    public void NC06_UnexpectedAdditionalMutantRecord_FailsClosed()
    {
        RequireEvidence();

        var path = MutatedOutcomes(AppendPhantomOutcome);
        AssertDiffers(path);

        var act = () => CargoMutantsIndependentWitness.Reconcile(MutantsPath, path);
        act.Should().Throw<InvalidOperationException>(
            "an outcome for a mutant that was never generated must fail closed");
    }

    [Fact]
    public void NC07_MissingMutantRecord_FailsClosed()
    {
        RequireEvidence();

        var path = MutatedOutcomes(DropOneMutantOutcome);
        AssertDiffers(path);

        var act = () => CargoMutantsIndependentWitness.Reconcile(MutantsPath, path);
        act.Should().Throw<InvalidOperationException>(
            "a generated mutant with no outcome must fail closed, never be assumed caught");
    }

    [Fact]
    public void NC08_AlteredOutcomeClassification_FailsClosed()
    {
        RequireEvidence();

        // Flip the first MISSED outcome to CaughtMutant while leaving the engine's own
        // reported counts untouched: the independent recount must disagree with them.
        var path = MutatedOutcomes(ReplaceFirstMissedSummary, "CaughtMutant");
        AssertDiffers(path);

        var act = () => CargoMutantsIndependentWitness.Reconcile(MutantsPath, path);
        act.Should().Throw<InvalidOperationException>(
            "an altered classification that contradicts the report's own totals must fail closed");
    }

    [Fact]
    public void NC09_AlteredReportedMetrics_FailsClosed()
    {
        RequireEvidence();

        var path = MutatedOutcomes(root => SetTopLevelNumber(root, "caught", 22));
        AssertDiffers(path);

        var act = () => CargoMutantsIndependentWitness.Reconcile(MutantsPath, path);
        act.Should().Throw<InvalidOperationException>(
            "a report whose own totals do not match its rows must fail closed");
    }

    [Fact]
    public void NC10_UnsupportedReportSchema_FailsClosed()
    {
        RequireEvidence();

        var path = TempPath();
        File.WriteAllText(path, "{\"schema\":\"cargo-mutants/99\",\"data\":\"unknown shape\"}");
        AssertDiffers(path);

        var act = () => CargoMutantsIndependentWitness.Reconcile(MutantsPath, path);
        act.Should().Throw<InvalidOperationException>(
            "an unsupported report schema must fail closed rather than be guessed");
    }

    [Fact]
    public void NC11_DuplicateMutantDescriptor_FailsClosed()
    {
        RequireEvidence();

        var path = TempPath();
        using var doc = JsonDocument.Parse(File.ReadAllText(MutantsPath));
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartArray();
            foreach (var item in doc.RootElement.EnumerateArray()) item.WriteTo(writer);
            foreach (var item in doc.RootElement.EnumerateArray()) item.WriteTo(writer);
            writer.WriteEndArray();
        }
        File.WriteAllBytes(path, stream.ToArray());
        AssertDiffers(path);

        var act = () => CargoMutantsIndependentWitness.Reconcile(path, OutcomesPath);
        act.Should().Throw<InvalidOperationException>(
            "a duplicated mutant descriptor cannot be counted twice");
    }

    [Fact]
    public void NC12_EmptyPopulation_FailsClosed()
    {
        RequireEvidence();

        var path = TempPath();
        File.WriteAllText(path, "[]");
        AssertDiffers(path);

        var act = () => CargoMutantsIndependentWitness.Reconcile(path, OutcomesPath);
        act.Should().Throw<InvalidOperationException>(
            "an empty population cannot be reported as a campaign");
    }

    [Fact]
    public void NC13_PreservedEvidenceIsNeverModifiedByAControl()
    {
        RequireEvidence();

        var before = File.ReadAllText(OutcomesPath);
        var beforeMutants = File.ReadAllText(MutantsPath);

        _ = MutatedOutcomes(ReplaceFirstMutantSummary, "Timeout");
        _ = MutatedOutcomes(DropOneMutantOutcome);
        _ = MutatedOutcomes(AppendPhantomOutcome);

        File.ReadAllText(OutcomesPath).Should().Be(before,
            "negative controls must operate on copies, never on preserved evidence");
        File.ReadAllText(MutantsPath).Should().Be(beforeMutants);
    }

    [Fact]
    public void CrossPlatform_WindowsEvidenceYieldsTheSamePopulationAsLinux()
    {
        // R-02 closure evidence: cargo-mutants 25.0.0 executed on windows-latest
        // produced the same population as ubuntu-latest. The reports differ in
        // embedded paths and hashes; the POPULATION must be identical, which is
        // the semantic reproducibility contract (D-MD011).
        var windowsOutcomes = Path.Combine(EvidenceDir, "native-cargo-outcomes-windows-49044669337.json");
        var windowsMutants = Path.Combine(EvidenceDir, "native-cargo-mutants-windows-49044669337.json");

        if (!File.Exists(windowsOutcomes) || !File.Exists(windowsMutants))
        {
            throw new InvalidOperationException(
                "the Windows cargo-mutants evidence pair must be present to demonstrate " +
                "cross-platform reproducibility");
        }

        var linux = CargoMutantsIndependentWitness.Reconcile(MutantsPath, OutcomesPath);
        var windows = CargoMutantsIndependentWitness.Reconcile(windowsMutants, windowsOutcomes);

        windows.TotalGenerated.Should().Be(linux.TotalGenerated);
        windows.Caught.Should().Be(linux.Caught);
        windows.Missed.Should().Be(linux.Missed);
        windows.TimedOut.Should().Be(linux.TimedOut);
        windows.Unviable.Should().Be(linux.Unviable);
        windows.DefinitiveKillRatio.Should().BeApproximately(linux.DefinitiveKillRatio, 1e-12);
    }

    [Fact]
    public void Classification_PreservesNativeVocabulary()
    {
        CargoMutantsIndependentWitness.Classify("CaughtMutant").Should().Be("Killed");
        CargoMutantsIndependentWitness.Classify("MissedMutant").Should().Be("Survived");
        CargoMutantsIndependentWitness.Classify("Timeout").Should().Be("TimedOut");
        CargoMutantsIndependentWitness.Classify("Unviable").Should().Be("CompileError");

        var act = () => CargoMutantsIndependentWitness.Classify("Baseline");
        act.Should().Throw<InvalidOperationException>(
            "the unmutated control run is not a mutant outcome");
    }

    // ============================================================ HELPERS

    private static string TempPath() => Path.Combine(Path.GetTempPath(), $"cargo-nc-{Guid.NewGuid():n}.json");

    /// <summary>
    /// Applies a transformation to the genuine outcomes document and writes the
    /// result to a fresh temporary file. The preserved evidence is never written.
    /// </summary>
    private static string MutatedOutcomes(Func<JsonElement, JsonElement> transform)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(OutcomesPath));
        var mutated = transform(doc.RootElement);
        var path = TempPath();
        File.WriteAllText(path, mutated.GetRawText());
        return path;
    }

    private static string MutatedOutcomes(Func<JsonElement, string, JsonElement> transform, string argument)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(OutcomesPath));
        var mutated = transform(doc.RootElement, argument);
        var path = TempPath();
        File.WriteAllText(path, mutated.GetRawText());
        return path;
    }

    private static JsonElement ReplaceFirstMutantSummary(JsonElement root, string newSummary)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            foreach (var prop in root.EnumerateObject())
            {
                if (prop.NameEquals("outcomes"))
                {
                    WriteOutcomesArray(writer, prop.Value, () => newSummary, newSummary);
                }
                else
                {
                    writer.WritePropertyName(prop.Name);
                    prop.Value.WriteTo(writer);
                }
            }
            writer.WriteEndObject();
        }
        return Parse(stream);
    }

    private static JsonElement ReplaceFirstMissedSummary(JsonElement root, string newSummary)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            foreach (var prop in root.EnumerateObject())
            {
                if (prop.NameEquals("outcomes"))
                {
                    WriteOutcomesArray(writer, prop.Value, () => newSummary, newSummary, onlyMissed: true);
                }
                else
                {
                    writer.WritePropertyName(prop.Name);
                    prop.Value.WriteTo(writer);
                }
            }
            writer.WriteEndObject();
        }
        return Parse(stream);
    }

    private static JsonElement DuplicateFirstMutantOutcome(JsonElement root)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            foreach (var prop in root.EnumerateObject())
            {
                if (prop.NameEquals("outcomes"))
                {
                    writer.WritePropertyName("outcomes");
                    writer.WriteStartArray();
                    var list = prop.Value.EnumerateArray().ToList();
                    foreach (var item in list) item.WriteTo(writer);
                    list.First(i => i.TryGetProperty("scenario", out var sc) && sc.ValueKind == JsonValueKind.Object && sc.TryGetProperty("Mutant", out _)).WriteTo(writer);
                    writer.WriteEndArray();
                }
                else
                {
                    writer.WritePropertyName(prop.Name);
                    prop.Value.WriteTo(writer);
                }
            }
            writer.WriteEndObject();
        }
        return Parse(stream);
    }

    private static readonly string PhantomOutcome = """
        {
          "scenario": {
            "Mutant": {
              "package": "native-qual-rust",
              "file": "src/phantom.rs",
              "function": { "function_name": "phantom", "return_type": "-> i64" },
              "span": { "start": { "line": 9999, "column": 1 }, "end": { "line": 9999, "column": 2 } },
              "replacement": "phantom",
              "genre": "FnValue"
            }
          },
          "summary": "MissedMutant"
        }
        """;

    private static JsonElement AppendPhantomOutcome(JsonElement root)
    {
        // Built as a literal and parsed rather than hand-written with a Utf8JsonWriter:
        // a writer sequence one EndObject out of balance would silently produce a
        // different defect than the one the control is meant to inject.
        var phantom = JsonDocument.Parse(PhantomOutcome).RootElement.Clone();

        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            foreach (var prop in root.EnumerateObject())
            {
                if (prop.NameEquals("outcomes"))
                {
                    writer.WritePropertyName("outcomes");
                    writer.WriteStartArray();
                    foreach (var item in prop.Value.EnumerateArray()) item.WriteTo(writer);
                    phantom.WriteTo(writer);
                    writer.WriteEndArray();
                }
                else
                {
                    writer.WritePropertyName(prop.Name);
                    prop.Value.WriteTo(writer);
                }
            }
            writer.WriteEndObject();
        }
        return Parse(stream);
    }

    private static JsonElement DropOneMutantOutcome(JsonElement root)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            foreach (var prop in root.EnumerateObject())
            {
                if (prop.NameEquals("outcomes"))
                {
                    var list = prop.Value.EnumerateArray().ToList();
                    var isMutantResult = (System.Func<JsonElement,bool>)(i => i.TryGetProperty("scenario", out var sc) && sc.ValueKind == JsonValueKind.Object && sc.TryGetProperty("Mutant", out _));
                    var kept = list.Where(i => !isMutantResult(i)).ToList();
                    kept.AddRange(list.Where(isMutantResult).Skip(1));

                    writer.WritePropertyName("outcomes");
                    writer.WriteStartArray();
                    foreach (var item in kept) item.WriteTo(writer);
                    writer.WriteEndArray();
                }
                else
                {
                    writer.WritePropertyName(prop.Name);
                    prop.Value.WriteTo(writer);
                }
            }
            writer.WriteEndObject();
        }
        return Parse(stream);
    }

    private static JsonElement SetTopLevelNumber(JsonElement root, string key, int value)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            foreach (var prop in root.EnumerateObject())
            {
                if (prop.NameEquals(key))
                {
                    writer.WritePropertyName(key);
                    writer.WriteNumberValue(value);
                }
                else
                {
                    writer.WritePropertyName(prop.Name);
                    prop.Value.WriteTo(writer);
                }
            }
            writer.WriteEndObject();
        }
        return Parse(stream);
    }

    private static void WriteOutcomesArray(
        Utf8JsonWriter writer,
        JsonElement outcomes,
        Func<string> summaryFactory,
        string summary,
        bool onlyMissed = false)
    {
        writer.WritePropertyName("outcomes");
        writer.WriteStartArray();

        var replaced = false;
        foreach (var item in outcomes.EnumerateArray())
        {
            // A mutant result is identified structurally: scenario is an object carrying a
            // Mutant. The control run's scenario is a STRING, so element kinds are checked
            // before reading properties from them.
            var hasScenario = item.TryGetProperty("scenario", out var sc);
            var isMutant = hasScenario &&
                           sc.ValueKind == JsonValueKind.Object &&
                           sc.TryGetProperty("Mutant", out _);

            var isMissed = isMutant &&
                           item.TryGetProperty("summary", out var sEl) &&
                           sEl.ValueKind == JsonValueKind.String &&
                           sEl.GetString() == "MissedMutant";

            var replace = isMutant && !replaced && (!onlyMissed || isMissed);

            if (replace)
            {
                writer.WriteStartObject();
                foreach (var p in item.EnumerateObject())
                {
                    if (p.NameEquals("summary"))
                    {
                        writer.WritePropertyName("summary");
                        writer.WriteStringValue(summaryFactory());
                    }
                    else
                    {
                        writer.WritePropertyName(p.Name);
                        p.Value.WriteTo(writer);
                    }
                }
                writer.WriteEndObject();
                replaced = true;
                continue;
            }
            item.WriteTo(writer);
        }

        writer.WriteEndArray();
    }

    private static JsonElement Parse(MemoryStream stream) =>
        JsonDocument.Parse(stream.ToArray()).RootElement.Clone();

    /// <summary>
    /// Asserts the mutated file really differs from the preserved evidence, so a
    /// control cannot pass vacuously.
    /// </summary>
    private static void AssertDiffers(string path)
    {
        File.Exists(path).Should().BeTrue("the mutated control file must exist");
        File.ReadAllText(path).Should().NotBe(File.ReadAllText(OutcomesPath),
            "the negative control must actually modify the evidence; an unmodified control " +
            "would pass vacuously");
    }
}