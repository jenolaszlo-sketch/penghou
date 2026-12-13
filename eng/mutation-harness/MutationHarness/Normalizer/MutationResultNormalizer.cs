using System.Text.Json;
using MutationHarness.Adapters.StrykerDotNet;
using MutationHarness.Adapters.CargoMutants;
using MutationHarness.Adapters.StrykerJS;
using MutationHarness.Adapters.DefectiveVariants;
using Adapters = MutationHarness.Adapters;

namespace MutationHarness.Normalizer;

/// <summary>
/// Normalizes tool-specific mutation results to canonical outcomes and scores
/// per PENGHOU-MUTATION-CONTRACT-2026-R1.
/// </summary>
public sealed class MutationResultNormalizer
{
    /// <summary>
    /// Normalizes a Stryker.NET mutation result to canonical form.
    /// </summary>
    public NormalizedMutationResult Normalize(StrykerDotNetResult result, string campaignId, string configHash)
    {
        var population = MapStrykerPopulation(result);
        var scores = CanonicalScores.FromPopulation(population, result.MutationScore, "Stryker.NET: Killed / TotalMutants");

        return new NormalizedMutationResult
        {
            CampaignId = campaignId,
            Tool = "Stryker.NET",
            ToolVersion = result.ToolVersion,
            Population = population,
            Scores = scores,
            Denominator = population.DkrDenominator,
            NativeScore = result.MutationScore,
            NativeScoreFormula = "Stryker.NET: Killed / TotalMutants",
            UnresolvedCount = population.UnresolvedCount,
            Artifacts = ConvertArtifacts(result.Artifacts),
            EvidenceHashes = ConvertEvidenceHashes(result.EvidenceHashes),
            ConfigurationIdentity = configHash
        };
    }

    /// <summary>
    /// Normalizes a cargo-mutants mutation result to canonical form.
    /// </summary>
    public NormalizedMutationResult Normalize(CargoMutantsResult result, string campaignId, string configHash)
    {
        var population = MapCargoMutantsPopulation(result);
        var scores = CanonicalScores.FromPopulation(population, result.MutationScore, "cargo-mutants: Killed / TotalMutants");

        return new NormalizedMutationResult
        {
            CampaignId = campaignId,
            Tool = "cargo-mutants",
            ToolVersion = result.ToolVersion,
            Population = population,
            Scores = scores,
            Denominator = population.DkrDenominator,
            NativeScore = result.MutationScore,
            NativeScoreFormula = "cargo-mutants: Killed / TotalMutants",
            UnresolvedCount = population.UnresolvedCount,
            Artifacts = ConvertArtifacts(result.Artifacts),
            EvidenceHashes = ConvertEvidenceHashes(result.EvidenceHashes),
            ConfigurationIdentity = configHash
        };
    }

    /// <summary>
    /// Normalizes a Stryker-JS mutation result to canonical form.
    /// </summary>
    public NormalizedMutationResult Normalize(StrykerJSResult result, string campaignId, string configHash)
    {
        var population = MapStrykerJSPopulation(result);
        var scores = CanonicalScores.FromPopulation(population, result.MutationScore, "Stryker-JS: Killed / TotalMutants");

        return new NormalizedMutationResult
        {
            CampaignId = campaignId,
            Tool = "Stryker-JS",
            ToolVersion = result.ToolVersion,
            Population = population,
            Scores = scores,
            Denominator = population.DkrDenominator,
            NativeScore = result.MutationScore,
            NativeScoreFormula = "Stryker-JS: Killed / TotalMutants",
            UnresolvedCount = population.UnresolvedCount,
            Artifacts = ConvertArtifacts(result.Artifacts),
            EvidenceHashes = ConvertEvidenceHashes(result.EvidenceHashes),
            ConfigurationIdentity = configHash
        };
    }

    /// <summary>
    /// Normalizes a defective variants result to canonical form.
    /// </summary>
    public NormalizedMutationResult Normalize(DefectiveVariantsResult result, string campaignId, string configHash)
    {
        var population = MapDefectiveVariantsPopulation(result);
        var scores = CanonicalScores.FromPopulation(population, result.DetectionRate * 100, "DefectiveVariants: Detected / (Detected + Undetected)");

        return new NormalizedMutationResult
        {
            CampaignId = campaignId,
            Tool = "defective-variants",
            ToolVersion = "1.0.0",
            Population = population,
            Scores = scores,
            Denominator = population.DkrDenominator,
            NativeScore = result.DetectionRate * 100,
            NativeScoreFormula = "DefectiveVariants: Detected / (Detected + Undetected)",
            UnresolvedCount = population.UnresolvedCount,
            Artifacts = ConvertArtifacts(result.Artifacts),
            EvidenceHashes = ConvertEvidenceHashes(result.EvidenceHashes),
            ConfigurationIdentity = configHash
        };
    }

    private Population MapStrykerPopulation(StrykerDotNetResult result)
    {
        var pop = new Population
        {
            TotalGenerated = result.TotalMutants,
            Killed = result.Killed,
            Survived = result.Survived,
            TimedOut = result.Timeout,
            NoCoverage = result.NoCoverage,
            CompileError = result.CompileError,
            RuntimeError = result.RuntimeError,
            Excluded = result.Excluded,
            Cancelled = result.Cancelled,
            EquivalentSuspected = 0,
            EquivalentProven = 0,
            Unknown = 0
        };

        return pop;
    }

    private Population MapCargoMutantsPopulation(CargoMutantsResult result)
    {
        var pop = new Population
        {
            TotalGenerated = result.TotalMutants,
            Killed = result.Killed,
            Survived = result.Survived,
            TimedOut = result.Timeout,
            NoCoverage = result.NoCoverage,
            CompileError = result.BuildFailure,
            RuntimeError = result.TestError,
            Excluded = result.Skipped,
            Cancelled = 0,
            EquivalentSuspected = 0,
            EquivalentProven = 0,
            Unknown = 0
        };

        return pop;
    }

    private Population MapStrykerJSPopulation(StrykerJSResult result)
    {
        var pop = new Population
        {
            TotalGenerated = result.TotalMutants,
            Killed = result.Killed,
            Survived = result.Survived,
            TimedOut = result.TimedOut,
            NoCoverage = result.NoCoverage,
            CompileError = result.CompileError,
            RuntimeError = result.RuntimeError,
            Excluded = result.Ignored,
            Cancelled = 0,
            EquivalentSuspected = 0,
            EquivalentProven = 0,
            Unknown = 0
        };

        return pop;
    }

    private Population MapDefectiveVariantsPopulation(DefectiveVariantsResult result)
    {
        var pop = new Population
        {
            TotalGenerated = result.TotalVariants,
            Killed = result.Detected,
            Survived = result.Undetected,
            TimedOut = 0,
            NoCoverage = 0,
            CompileError = result.BuildFailures,
            RuntimeError = result.TestErrors,
            Excluded = 0,
            Cancelled = 0,
            EquivalentSuspected = 0,
            EquivalentProven = 0,
            Unknown = 0
        };

        return pop;
    }

    /// <summary>
    /// Maps a tool-native outcome string to canonical outcome.
    /// </summary>
    public CanonicalOutcome MapOutcome(string tool, string toolOutcome)
    {
        return (tool.ToLowerInvariant(), toolOutcome.ToLowerInvariant()) switch
        {
            // Stryker.NET mappings
            ("stryker.net", "killed") => CanonicalOutcome.Killed,
            ("stryker.net", "survived") => CanonicalOutcome.Survived,
            ("stryker.net", "timeout") => CanonicalOutcome.TimedOut,
            ("stryker.net", "nocoverage") => CanonicalOutcome.NoCoverage,
            ("stryker.net", "compileerror") => CanonicalOutcome.CompileError,
            ("stryker.net", "ignored") => CanonicalOutcome.Excluded,
            ("stryker.net", "error") => CanonicalOutcome.RuntimeError,
            ("stryker.net", "runtimeerror") => CanonicalOutcome.RuntimeError,

            // cargo-mutants mappings
            ("cargo-mutants", "killed") => CanonicalOutcome.Killed,
            ("cargo-mutants", "survived") => CanonicalOutcome.Survived,
            ("cargo-mutants", "timeout") => CanonicalOutcome.TimedOut,
            ("cargo-mutants", "buildfailure") => CanonicalOutcome.CompileError,
            ("cargo-mutants", "testerror") => CanonicalOutcome.RuntimeError,
            ("cargo-mutants", "skipped") => CanonicalOutcome.Excluded,

            // Stryker-JS mappings
            ("stryker-js", "killed") => CanonicalOutcome.Killed,
            ("stryker-js", "survived") => CanonicalOutcome.Survived,
            ("stryker-js", "timedout") => CanonicalOutcome.TimedOut,
            ("stryker-js", "nocoverage") => CanonicalOutcome.NoCoverage,
            ("stryker-js", "compileerror") => CanonicalOutcome.CompileError,
            ("stryker-js", "runtimeerror") => CanonicalOutcome.RuntimeError,
            ("stryker-js", "ignored") => CanonicalOutcome.Excluded,

            // Defective variants mappings
            ("defective-variants", "detected") => CanonicalOutcome.Killed,
            ("defective-variants", "undetected") => CanonicalOutcome.Survived,
            ("defective-variants", "buildfailure") => CanonicalOutcome.CompileError,
            ("defective-variants", "testerror") => CanonicalOutcome.RuntimeError,

            _ => CanonicalOutcome.Unknown
        };
    }

    private Normalizer.MutationArtifacts ConvertArtifacts(Adapters.MutationArtifacts source)
    {
        return new Normalizer.MutationArtifacts
        {
            RawReportPath = source.RawReportPath,
            HtmlReportPath = source.HtmlReportPath,
            MarkdownReportPath = source.MarkdownReportPath,
            CheckpointPath = source.CheckpointPath,
            TestResultsPath = source.TestResultsPath,
            CoverageReportPath = source.CoverageReportPath
        };
    }

    private Normalizer.EvidenceHashes ConvertEvidenceHashes(Adapters.EvidenceHashes source)
    {
        return new Normalizer.EvidenceHashes
        {
            RawReportSha256 = source.RawReportSha256,
            TestResultsSha256 = source.TestResultsSha256,
            CoverageReportSha256 = source.CoverageReportSha256,
            ManifestSha256 = source.ManifestSha256
        };
    }
}

/// <summary>
/// Normalized mutation result with canonical outcomes and scores.
/// </summary>
public sealed class NormalizedMutationResult
{
    public string CampaignId { get; set; } = string.Empty;
    public string Tool { get; set; } = string.Empty;
    public string ToolVersion { get; set; } = string.Empty;
    public Population Population { get; set; } = new();
    public CanonicalScores Scores { get; set; } = new();
    public int Denominator { get; set; }
    public double NativeScore { get; set; }
    public string NativeScoreFormula { get; set; } = string.Empty;
    public int UnresolvedCount { get; set; }
    public Normalizer.MutationArtifacts Artifacts { get; set; } = new();
    public Normalizer.EvidenceHashes EvidenceHashes { get; set; } = new();
    public string ConfigurationIdentity { get; set; } = string.Empty;

    /// <summary>
    /// Provenance binding. Required by NC-06 (source freshness), NC-11 (scope
    /// containment) and NC-12 (comparability): a measurement without a binding
    /// cannot be checked against any of them.
    /// </summary>
    public CampaignIdentity? CampaignIdentity { get; set; }
}

/// <summary>Provenance of a normalized measurement.</summary>
public sealed class CampaignIdentity
{
    public string ProjectId { get; set; } = string.Empty;
    public string Component { get; set; } = string.Empty;
    public string SourceRevision { get; set; } = string.Empty;
    public string TestSourceRevision { get; set; } = string.Empty;
    public string ExecutionEnvironment { get; set; } = string.Empty;
}