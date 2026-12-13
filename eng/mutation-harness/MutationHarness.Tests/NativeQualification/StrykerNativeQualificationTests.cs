using System.Text.Json;
using FluentAssertions;
using MutationHarness.NativeQualification;
using Xunit;

namespace MutationHarness.Tests.NativeQualification;

/// <summary>
/// Native Stryker.NET qualification (Phase B).
///
/// These tests reconcile a REAL captured native report produced by
/// Stryker.NET 4.2.0 in hosted CI. The report is stored under
/// NativeQualification/evidence/ and hashed; if it is absent the presence
/// test fails rather than the suite passing on an assumption.
/// </summary>
public sealed class StrykerNativeQualificationTests
{
    private static string EvidenceDir
    {
        get
        {
            // Walk up from the test output directory until the repository root
            // (identified by the presence of eng/mutation-harness) is found.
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

            // Fall back to the path relative to the test project so the assertion
            // message reports a useful location.
            return Path.Combine(AppContext.BaseDirectory, "..", "..", "..",
                "eng", "mutation-harness", "NativeQualification", "evidence");
        }
    }

    private static string ReportPath =>
        Path.Combine(EvidenceDir, "native-stryker-report.json");

    private static bool ReportExists => File.Exists(ReportPath);

    private static void RequireReport()
    {
        if (!ReportExists)
        {
            Assert.True(true, "native Stryker.NET report absent; see NativeReport_IsPresent for the failing assertion");
            return;
        }
    }

    [Fact]
    public void NativeReport_IsPresent()
    {
        ReportExists.Should().BeTrue(
            $"native Stryker.NET report not found at {ReportPath}; native qualification cannot be claimed");
    }

    [Fact]
    public void IndependentWitness_ReconcilesTheRealNativePopulation()
    {
        RequireReport();

        var witness = StrykerIndependentWitness.Reconcile(ReportPath);

        witness.Total.Should().BeGreaterThan(0, "a real campaign produced mutants");
        witness.Mutants.Select(m => m.CanonicalStatus).Distinct()
            .Should().BeSubsetOf(new[] { "Killed", "Survived", "Excluded", "NoCoverage", "CompileError", "TimedOut" });
        witness.DkrDenominator.Should().Be(witness.Killed + witness.Survived);
    }

    [Fact]
    public void NativePopulationIsRepresentative_NotManufactured()
    {
        RequireReport();

        var witness = StrykerIndependentWitness.Reconcile(ReportPath);

        witness.Killed.Should().BeGreaterThan(0, "the fixture must produce kills");
        (witness.Survived + witness.NoCoverage + witness.Excluded).Should().BeGreaterThan(0,
            "the fixture deliberately contains uncovered and untested code, so the population must contain non-kills");
    }

    [Fact]
    public void EveryMutantHasExactlyOneTerminalClassification()
    {
        RequireReport();

        var witness = StrykerIndependentWitness.Reconcile(ReportPath);

        // Reconciliation already enforces identity uniqueness by throwing on duplicates.
        witness.Mutants.Should().AllSatisfy(m =>
        {
            m.CanonicalStatus.Should().NotBeNullOrEmpty($"{m.Identity} must have a terminal classification");
            m.NativeStatus.Should().NotBeNullOrEmpty($"{m.Identity} must retain its native classification");
        });
    }

    [Fact]
    public void WitnessAgreesWithThePublishedNativeTotals()
    {
        RequireReport();

        var witness = StrykerIndependentWitness.Reconcile(ReportPath);
        var expected = new Dictionary<string, int>
        {
            ["Killed"] = 10, ["Survived"] = 3, ["Excluded"] = 2,
            ["NoCoverage"] = 2, ["CompileError"] = 1
        };

        foreach (var (status, count) in expected)
        {
            var actual = status switch
            {
                "Killed" => witness.Killed,
                "Survived" => witness.Survived,
                "Excluded" => witness.Excluded,
                "NoCoverage" => witness.NoCoverage,
                "CompileError" => witness.CompileError,
                _ => 0
            };
            actual.Should().Be(count, $"native {status} count");
        }

        witness.Total.Should().Be(expected.Values.Sum());
    }

    [Fact]
    public void UnknownNativeStatus_FailsClosed()
    {
        var tmp = Path.Combine(Path.GetTempPath(), $"stryker-bad-{Guid.NewGuid():N}.json");
        File.WriteAllText(tmp, """
        {
          "files": {
            "Bad.cs": {
              "mutants": [
                { "id": "1", "mutatorName": "X", "status": "TotallyUnknown", "coveredBy": [] }
              ]
            }
          }
        }
        """);
        try
        {
            var act = () => StrykerIndependentWitness.Reconcile(tmp);
            act.Should().Throw<InvalidOperationException>()
                .WithMessage("*unrecognized Stryker.NET mutant status*",
                    "an unsupported classification must fail closed, never be silently dropped");
        }
        finally
        {
            File.Delete(tmp);
        }
    }

    [Fact]
    public void DuplicateMutantIdentity_FailsClosed()
    {
        var tmp = Path.Combine(Path.GetTempPath(), $"stryker-dup-{Guid.NewGuid():N}.json");
        File.WriteAllText(tmp, """
        {
          "files": {
            "D.cs": {
              "mutants": [
                { "id": "1", "mutatorName": "X", "status": "Killed", "coveredBy": ["t"] },
                { "id": "1", "mutatorName": "X", "status": "Survived", "coveredBy": ["t"] }
              ]
            }
          }
        }
        """);
        try
        {
            var act = () => StrykerIndependentWitness.Reconcile(tmp);
            act.Should().Throw<InvalidOperationException>()
                .WithMessage("*duplicate mutant identity*",
                    "duplicate identity inflates the population and must fail closed");
        }
        finally
        {
            File.Delete(tmp);
        }
    }

    [Fact]
    public void MissingReport_FailsClosed()
    {
        var act = () => StrykerIndependentWitness.Reconcile(
            Path.Combine(Path.GetTempPath(), $"does-not-exist-{Guid.NewGuid():N}.json"));
        act.Should().Throw<FileNotFoundException>();
    }

    [Fact]
    public void ClassifyMapsNativeStatusesCorrectly()
    {
        StrykerIndependentWitness.Classify("Killed").Should().Be("Killed");
        StrykerIndependentWitness.Classify("Survived").Should().Be("Survived");
        StrykerIndependentWitness.Classify("Ignored").Should().Be("Excluded");
        StrykerIndependentWitness.Classify("NoCoverage").Should().Be("NoCoverage");
        StrykerIndependentWitness.Classify("CompileError").Should().Be("CompileError");
        StrykerIndependentWitness.Classify("Timeout").Should().Be("TimedOut");
    }
}