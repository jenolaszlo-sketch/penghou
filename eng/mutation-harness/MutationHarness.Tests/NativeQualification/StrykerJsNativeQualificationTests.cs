using System.Text.Json;
using FluentAssertions;
using MutationHarness.Adapters.StrykerJS;
using MutationHarness.NativeQualification;
using Xunit;

namespace MutationHarness.Tests.NativeQualification;

/// <summary>
/// Native StrykerJS qualification (PENGHOU-MUTATION-NATIVE-QUALIFICATION-01).
///
/// Evidence is a genuine report produced by StrykerJS 10.1.1 executing
/// vitest against the JS fixture. The engine identity and population are read
/// from the report itself; nothing here asserts an assumed version.
/// </summary>
public sealed class StrykerJsNativeQualificationTests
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

    private static string ReportPath => Path.Combine(EvidenceDir, "native-strykerjs-report.json");

    private void RequireReport()
    {
        if (!File.Exists(ReportPath))
        {
            throw new InvalidOperationException(
                $"the genuine native StrykerJS report must be present at {ReportPath}; " +
                "StrykerJS native qualification cannot be claimed against synthetic data");
        }
    }

    [Fact]
    public void NativeReport_IsPresent()
    {
        File.Exists(ReportPath).Should().BeTrue(
            $"native StrykerJS report not found at {ReportPath}; native qualification cannot be claimed");
    }

    [Fact]
    public void GenuineReport_DeclaresItsOwnEngineIdentity()
    {
        RequireReport();

        var engine = NativeReportPipeline.DetectEngine(ReportPath);
        engine.Should().Be(NativeReportPipeline.EngineStrykerJs);

        var version = NativeReportPipeline.DetectEngineVersion(ReportPath, "unknown");
        version.Should().NotBe("unknown", "the report itself declares the engine version");
    }

    [Fact]
    public void GenuineReport_DerivesPopulationFromPerMutantRecords()
    {
        RequireReport();

        using var doc = JsonDocument.Parse(File.ReadAllText(ReportPath));
        var result = StrykerJSResult.FromJsonReport(doc.RootElement, "10.1.1");

        result.TotalMutants.Should().Be(20);
        result.Killed.Should().Be(15);
        result.Survived.Should().Be(3);
        result.NoCoverage.Should().Be(2);

        (result.Killed + result.Survived + result.NoCoverage)
            .Should().Be(result.TotalMutants, "every population member must be classified");
    }

    [Fact]
    public void GenuineReport_NormalizesToCanonicalScores()
    {
        RequireReport();

        var normalized = NativeReportPipeline.NormalizeStrykerJsReport(
            ReportPath, "strykerjs-qual", "config-identity");

        normalized.Tool.Should().Be("Stryker-JS", "the harness records the canonical tool id");
        normalized.ToolVersion.Should().Be("10.1.1",
            "the engine version must come from the report's own framework identity, not an assumption");
        normalized.Population.TotalGenerated.Should().Be(20);
        normalized.Denominator.Should().Be(18, "DKR denominator excludes the uncovered mutants");
        normalized.Scores.Dkr.Should().BeApproximately(15.0 / 18.0, 1e-9);
        normalized.NativeScore.Should().BeApproximately(75.0, 0.01,
            "StrykerJS reports Killed / TotalMutants = 15/20");
    }

    [Fact]
    public void GenuineReport_ReconcilesAgainstTheIndependentWitness()
    {
        RequireReport();

        var work = Path.Combine(Path.GetTempPath(), "strykerjs-qual", Guid.NewGuid().ToString("n"));
        Directory.CreateDirectory(work);
        try
        {
            var record = Path.Combine(work, "normalized.json");
            var normalized = NativeReportPipeline.NormalizeStrykerJsReport(
                ReportPath, "strykerjs-qual", "config-identity");
            NativeReportPipeline.WriteNormalizedRecord(normalized, ReportPath, record);

            var reconciliation = NativeReportPipeline.Reconcile(record, ReportPath);

            reconciliation.Reconciled.Should().BeTrue(
                $"independent reconciliation must pass on genuine evidence; findings: " +
                string.Join(" | ", reconciliation.Findings));
            reconciliation.RecomputedDenominator.Should().Be(18);
            reconciliation.Witness!.Total.Should().Be(20);
            reconciliation.Witness.Killed.Should().Be(15);
        }
        finally
        {
            try { Directory.Delete(work, true); } catch { /* best effort */ }
        }
    }

    [Fact]
    public void StrykerDotNetAndStrykerJsReports_AreDistinguishedByTheReportItself()
    {
        RequireReport();

        var netReport = Path.Combine(EvidenceDir, "native-stryker-report.json");
        if (!File.Exists(netReport)) return;

        NativeReportPipeline.DetectEngine(netReport)
            .Should().Be(NativeReportPipeline.EngineStrykerDotNet);
        NativeReportPipeline.DetectEngine(ReportPath)
            .Should().Be(NativeReportPipeline.EngineStrykerJs);
    }

    [Fact]
    public void UnrecognisedReport_FailsClosed()
    {
        var path = Path.Combine(Path.GetTempPath(), $"not-a-report-{Guid.NewGuid():n}.json");
        File.WriteAllText(path, """{ "hello": "world" }""");
        try
        {
            var act = () => NativeReportPipeline.NormalizeNativeReport(path, "c", "h");
            act.Should().Throw<InvalidOperationException>(
                "an unsupported report shape must not be normalized into a measurement");
        }
        finally
        {
            File.Delete(path);
        }
    }
}