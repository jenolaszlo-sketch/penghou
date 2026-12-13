using System.Text.Json;
using FluentAssertions;
using MutationHarness.Adapters.StrykerDotNet;
using Xunit;

namespace MutationHarness.Tests.NativeQualification;

/// <summary>
/// Population-derivation regression tests (PENGHOU-MUTATION-NATIVE-QUALIFICATION-01).
///
/// Material defect fixed here: <see cref="StrykerDotNetResult.FromJsonReport"/>
/// read the population from a summary block (totalMutants/killed/survived/...).
/// The genuine Stryker.NET 4.2.0 report shape — schemaVersion, thresholds,
/// projectRoot, files, testFiles — carries NO summary block at all, so the
/// production normalizer converted a real 18-mutant native campaign into a
/// zero population. These tests pin derivation from the per-mutant records,
/// the fail-closed rules, and the genuine report's independent recomputation.
/// </summary>
public sealed class StrykerReportDerivationTests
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

    private static string ReportPath => Path.Combine(EvidenceDir, "native-stryker-report.json");

    [Fact]
    public void GenuineReport_DerivesPopulationFromPerMutantRecords()
    {
        File.Exists(ReportPath).Should().BeTrue(
            $"the genuine native report must be present at {ReportPath}");

        using var doc = JsonDocument.Parse(File.ReadAllText(ReportPath));
        var result = StrykerDotNetResult.FromJsonReport(doc.RootElement, "4.2.0");

        // Recomputed independently from the raw artifact, not inherited.
        result.TotalMutants.Should().Be(18);
        result.Killed.Should().Be(10);
        result.Survived.Should().Be(3);
        result.Excluded.Should().Be(2);
        result.NoCoverage.Should().Be(2);
        result.CompileError.Should().Be(1);

        (result.Killed + result.Survived + result.Excluded + result.NoCoverage + result.CompileError)
            .Should().Be(result.TotalMutants, "every population member must be classified");
    }

    [Fact]
    public void GenuineReport_MutationScoreIsRecomputedFromDerivedCounts()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(ReportPath));
        var result = StrykerDotNetResult.FromJsonReport(doc.RootElement, "4.2.0");

        // The genuine report has no mutationScore field; the score must be
        // recomputed from the derived population instead of defaulting to 0.
        result.MutationScore.Should().BeApproximately(55.56, 0.01);
    }

    [Fact]
    public void GenuineReport_HasNoSilentParseError()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(ReportPath));
        var result = StrykerDotNetResult.FromJsonReport(doc.RootElement, "4.2.0");

        (result.RawError ?? string.Empty).Should().BeEmpty(
            "a clean genuine report must not raise a silent parse discrepancy");
    }

    [Fact]
    public void ReportWithoutFilesObject_FailsClosed()
    {
        using var doc = JsonDocument.Parse("""{ "schemaVersion": "1.0.0" }""");

        var act = () => StrykerDotNetResult.FromJsonReport(doc.RootElement, "4.2.0");

        act.Should().Throw<InvalidOperationException>(
            "a report with no population cannot be parsed into a campaign result");
    }

    [Fact]
    public void ReportWithNoMutants_FailsClosed()
    {
        using var doc = JsonDocument.Parse(
            """{ "files": { "a.cs": { "language": "csharp", "source": "", "mutants": [] } } }""");

        var act = () => StrykerDotNetResult.FromJsonReport(doc.RootElement, "4.2.0");

        act.Should().Throw<InvalidOperationException>(
            "an empty population must not be reportable as a campaign");
    }

    [Fact]
    public void UnrecognizedStatus_FailsClosed()
    {
        using var doc = JsonDocument.Parse(
            """
            { "files": { "a.cs": { "mutants": [ { "id": "1", "status": "Quantum" } ] } } }
            """);

        var act = () => StrykerDotNetResult.FromJsonReport(doc.RootElement, "4.2.0");

        act.Should().Throw<InvalidOperationException>(
            "an unsupported classification must fail closed, never be absorbed into Cancelled");
    }

    [Fact]
    public void DuplicateMutantIdentity_FailsClosed()
    {
        using var doc = JsonDocument.Parse(
            """
            { "files": { "a.cs": { "mutants": [
                   { "id": "1", "status": "Killed" },
                   { "id": "1", "status": "Survived" } ] } } }
            """);

        var act = () => StrykerDotNetResult.FromJsonReport(doc.RootElement, "4.2.0");

        act.Should().Throw<InvalidOperationException>(
            "a duplicated population member must not be counted twice");
    }

    [Fact]
    public void SummaryBlock_IsCrossCheckedAndDisagreementIsRecorded()
    {
        using var doc = JsonDocument.Parse(
            """
            { "totalMutants": 2, "killed": 9,
              "files": { "a.cs": { "mutants": [
                   { "id": "1", "status": "Killed" },
                   { "id": "2", "status": "Survived" } ] } } }
            """);

        var result = StrykerDotNetResult.FromJsonReport(doc.RootElement, "4.2.0");

        // The per-mutant records win, and the disagreement is surfaced rather
        // than silently preferred.
        result.Killed.Should().Be(1);
        result.TotalMutants.Should().Be(2);
        result.RawError.Should().Contain("summary 'killed'=9 disagrees with per-mutant count=1");
    }

    [Fact]
    public void LegacySummaryOnlyReport_IsRejectedRatherThanZeroed()
    {
        // Older Stryker.NET report shapes carry only summary counts. Such a
        // report cannot be independently reconciled, so it is rejected instead
        // of being normalised into a fabricated (zero) population that would
        // flow into a canonical score.
        using var doc = JsonDocument.Parse(
            """
            { "mutationScore": 80.0, "totalMutants": 5, "killed": 4, "survived": 1 }
            """);

        var act = () => StrykerDotNetResult.FromJsonReport(doc.RootElement, "3.0.0");

        act.Should().Throw<InvalidOperationException>(
            "a report with no per-mutant records must not produce a population");
    }
}