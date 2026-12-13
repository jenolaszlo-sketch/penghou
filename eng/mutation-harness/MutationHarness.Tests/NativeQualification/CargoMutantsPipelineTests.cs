using System.Text.Json;
using FluentAssertions;
using MutationHarness.Adapters.CargoMutants;
using MutationHarness.NativeQualification;
using Xunit;

namespace MutationHarness.Tests.NativeQualification;

/// <summary>
/// Production cargo-mutants parsing and pipeline qualification
/// (PENGHOU-MUTATION-DISTRIBUTION-01, Phases B/E).
///
/// Material defect fixed and pinned here: the production parser read root
/// summary keys `killed`/`survived`, which do not exist in a genuine
/// cargo-mutants report (it reports `caught`/`missed`), so a real 22-mutant
/// campaign normalized to a ZERO population. The parser now derives from the
/// per-outcome records and fails closed on unmapped summaries.
/// </summary>
public sealed class CargoMutantsPipelineTests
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

    private static string OutcomesPath => Path.Combine(EvidenceDir, "native-cargo-outcomes-49022316719.json");
    private static string MutantsPath => Path.Combine(EvidenceDir, "native-cargo-mutants-49022316719.json");

    private void RequireEvidence()
    {
        if (!File.Exists(OutcomesPath) || !File.Exists(MutantsPath))
        {
            throw new InvalidOperationException(
                "the genuine cargo-mutants evidence pair must be present; pipeline qualification " +
                "cannot be claimed against synthetic data");
        }
    }

    [Fact]
    public void P1_ProductionParser_DerivesPopulationFromPerOutcomeRecords()
    {
        RequireEvidence();

        using var doc = JsonDocument.Parse(File.ReadAllText(OutcomesPath));
        var result = CargoMutantsResult.FromJsonReport(doc.RootElement, "25.0.0");

        result.TotalMutants.Should().Be(22);
        result.Killed.Should().Be(19);
        result.Survived.Should().Be(3);
        result.Timeout.Should().Be(0);
        result.BuildFailure.Should().Be(0);
        result.MutationScore.Should().BeApproximately(86.36, 0.01);
        result.RawError.Should().BeNullOrEmpty("the genuine report's own totals agree with its rows");
    }

    [Fact]
    public void P2_Pipeline_NormalizesTheGenuineCargoReport()
    {
        RequireEvidence();

        var normalized = NativeReportPipeline.NormalizeCargoMutantsReport(OutcomesPath, "cargo-qual", "cfg");

        normalized.Tool.Should().Be("cargo-mutants");
        normalized.Population.TotalGenerated.Should().Be(22);
        normalized.Population.Killed.Should().Be(19);
        normalized.Population.Survived.Should().Be(3);
        normalized.Denominator.Should().Be(22, "cargo-mutants has no coverage exclusion: DKR = caught/(caught+missed)");
        normalized.Scores.Dkr.Should().BeApproximately(19.0 / 22.0, 1e-9);
        normalized.EvidenceHashes.RawReportSha256.Should().Be(
            NativeReportPipeline.ComputeSha256(OutcomesPath));
    }

    [Fact]
    public void P3_Pipeline_ReconcilesAgainstTheIndependentCargoWitness()
    {
        RequireEvidence();

        var work = Path.Combine(Path.GetTempPath(), "cargo-pipeline", Guid.NewGuid().ToString("n"));
        Directory.CreateDirectory(work);
        try
        {
            var normalized = NativeReportPipeline.NormalizeCargoMutantsReport(OutcomesPath, "cargo-qual", "cfg");
            var record = Path.Combine(work, "normalized.json");
            NativeReportPipeline.WriteNormalizedRecord(normalized, OutcomesPath, record);

            var reconciliation = NativeReportPipeline.ReconcileEngine(record, OutcomesPath, MutantsPath);

            reconciliation.Reconciled.Should().BeTrue(
                "production normalization and the independent witness must agree on genuine evidence; " +
                "findings: " + string.Join(" | ", reconciliation.Findings));
            reconciliation.Witness!.Total.Should().Be(22);
            reconciliation.Witness.Killed.Should().Be(19);
            reconciliation.RecomputedDenominator.Should().Be(22);
        }
        finally
        {
            try { Directory.Delete(work, true); } catch { /* best effort */ }
        }
    }

    [Fact]
    public void P4_DetectEngine_IdentifiesBothCargoArtifacts()
    {
        RequireEvidence();

        NativeReportPipeline.DetectEngine(OutcomesPath).Should().Be(NativeReportPipeline.EngineCargoMutants);
        NativeReportPipeline.DetectEngine(MutantsPath).Should().Be(NativeReportPipeline.EngineCargoMutants);
    }

    [Fact]
    public void NC1_ProductionParser_UnmappedSummary_FailsClosed()
    {
        RequireEvidence();

        var path = Path.Combine(Path.GetTempPath(), $"cargo-nc-{Guid.NewGuid():n}.json");
        var text = File.ReadAllText(OutcomesPath).Replace("\"CaughtMutant\"", "\"CargoDidSomethingUnexpected\"", StringComparison.Ordinal);
        File.WriteAllText(path, text);

        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            var act = () => CargoMutantsResult.FromJsonReport(doc.RootElement, "25.0.0");
            act.Should().Throw<InvalidOperationException>(
                "an unmapped native summary must fail closed, never be absorbed");
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void NC2_ProductionParser_ReportWithoutOutcomes_FailsClosed()
    {
        var path = Path.Combine(Path.GetTempPath(), $"cargo-nc-{Guid.NewGuid():n}.json");
        File.WriteAllText(path, "{\"total_mutants\": 22, \"caught\": 19}");

        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            var act = () => CargoMutantsResult.FromJsonReport(doc.RootElement, "25.0.0");
            act.Should().Throw<InvalidOperationException>(
                "a report whose population cannot be derived from per-outcome records is not a report");
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void NC3_Pipeline_NonCargoReport_FailsClosed()
    {
        var path = Path.Combine(Path.GetTempPath(), $"cargo-nc-{Guid.NewGuid():n}.json");
        File.WriteAllText(path, "{\"hello\": \"world\"}");

        try
        {
            var act = () => NativeReportPipeline.NormalizeCargoMutantsReport(path, "c", "h");
            act.Should().Throw<InvalidOperationException>(
                "an unsupported report shape must never be normalized into a measurement");
        }
        finally { File.Delete(path); }
    }
}