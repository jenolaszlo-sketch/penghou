using FluentAssertions;
using MutationHarness.Normalizer;
using MutationHarness.Qualification;
using Xunit;

namespace MutationHarness.Tests.Qualification;

/// <summary>
/// Executable qualification of the six previously unenforced mandatory controls
/// (NC-06, NC-08, NC-09, NC-10 residual, NC-11, NC-12).
///
/// Every case states its expected outcome BEFORE execution.
/// </summary>
public sealed class ControlEnforcementTests
{
    private const string A40 = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    private const string AB64 = "ABABABABABABABABABABABABABABABABABABABABABABABABABABABABABABABAB";
    private const string AB64LOWER = "abABABABABABABABABABABABABABABABABABABABABABABABABABABABABABABAB";
    private const string CD64 = "CDCDCDCDCDCDCDCDCDCDCDCDCDCDCDCDCDCDCDCDCDCDCDCDCDCDCDCDCDCDCDCD";
    private const string B40 = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";

    private static NormalizedMutationResult Result(
        string sourceRevision = A40,
        string tool = "Stryker.NET",
        string toolVersion = "4.2.0",
        string configId = "sha256:cfg",
        int killed = 9, int survived = 2, int compile = 1, int runtime = 1)
    {
        var result = new NormalizedMutationResult
        {
            CampaignId = "MUT-QC-001",
            Tool = tool,
            ToolVersion = toolVersion,
            ConfigurationIdentity = configId,
            Population = new Population
            {
                TotalGenerated = killed + survived + compile + runtime,
                Killed = killed, Survived = survived,
                CompileError = compile, RuntimeError = runtime
            },
            Scores = CanonicalScores.FromPopulation(
                new Population
                {
                    TotalGenerated = killed + survived + compile + runtime,
                    Killed = killed, Survived = survived,
                    CompileError = compile, RuntimeError = runtime
                }, 75.0, "native"),
            Denominator = killed + survived,
            UnresolvedCount = runtime
        };
        result.Denominator = result.Population.DkrDenominator;
        result.CampaignIdentity = new CampaignIdentity
        {
            ProjectId = "QCFixture",
            Component = "Core",
            SourceRevision = sourceRevision,
            ExecutionEnvironment = "test-env"
        };
        return result;
    }

    private static string Fp(NormalizedMutationResult r) =>
        MutationHarness.Qualification.ControlEnforcement.SourceFingerprint.From(r, "test-env").Compute();

    // ------------------------------------------------------------------ NC-06

    [Fact]
    public void NC06_MatchingFingerprint_IsAccepted()
    {
        // EXPECTED: a result whose binding matches the declared fingerprint passes.
        var r = Result();
        var d = MutationHarness.Qualification.ControlEnforcement.EnforceSourceFreshness(Fp(r), r, "test-env");
        d.Passed.Should().BeTrue(d.Detail);
    }

    [Fact]
    public void NC06_DifferentSourceRevision_IsRejected()
    {
        // EXPECTED: a result from a different revision is refused as stale-source.
        var declared = Fp(Result());
        var result = Result(sourceRevision: B40);
        var d = MutationHarness.Qualification.ControlEnforcement.EnforceSourceFreshness(declared, result, "test-env");
        d.Passed.Should().BeFalse();
        d.ControlId.Should().Be("NC-06");
        d.Detail.Should().Contain("stale-source");
    }

    [Fact]
    public void NC06_DifferentToolVersion_IsRejected()
    {
        // EXPECTED: tool-version drift alone makes the report stale.
        var declared = Fp(Result());
        var result = Result(toolVersion: "4.1.0");
        var d = MutationHarness.Qualification.ControlEnforcement.EnforceSourceFreshness(declared, result, "test-env");
        d.Passed.Should().BeFalse();
        d.Detail.Should().Contain("stale-source");
    }

    [Fact]
    public void NC06_DifferentEnvironment_IsRejected()
    {
        // EXPECTED: the environment is part of the binding.
        var declared = Fp(Result());
        var result = Result();
        var d = MutationHarness.Qualification.ControlEnforcement.EnforceSourceFreshness(declared, result, "other-env");
        d.Passed.Should().BeFalse();
    }

    // ------------------------------------------------------------------ NC-10

    [Fact]
    public void NC10_MatchingArtifactDigest_IsAccepted()
    {
        // EXPECTED: a content digest match passes.
        var d = MutationHarness.Qualification.ControlEnforcement.EnforceArtifactFreshness(
            AB64, AB64LOWER, "server.dll");
        d.Passed.Should().BeTrue(d.Detail);
    }

    [Fact]
    public void NC10_MismatchedArtifactDigest_IsRejected()
    {
        // EXPECTED: a stale but identically-named artifact is caught by digest.
        var d = MutationHarness.Qualification.ControlEnforcement.EnforceArtifactFreshness(
            AB64, CD64, "server.dll");
        d.Passed.Should().BeFalse();
        d.Detail.Should().Contain("stale or wrong artifact");
    }

    [Fact]
    public void NC10_MissingDigest_IsRejectedAsInfrastructure()
    {
        // EXPECTED: absent digest binding is an infrastructure failure, never a pass.
        var d = MutationHarness.Qualification.ControlEnforcement.EnforceArtifactFreshness("", AB64, "server.dll");
        d.Passed.Should().BeFalse();
        d.Detail.Should().Contain("infrastructure failure");
    }

    // ------------------------------------------------------------------ NC-08

    [Fact]
    public void NC08_UniqueLedger_ReconcilesExactly()
    {
        // EXPECTED: a ledger with unique identities and full accounting passes.
        var ledger = new List<MutationHarness.Qualification.ControlEnforcement.MutantRecord>();
        for (var i = 1; i <= 13; i++)
        {
            var outcome = i <= 9 ? "Killed" : i <= 11 ? "Survived" : i == 12 ? "CompileError" : "RuntimeError";
            ledger.Add(new MutationHarness.Qualification.ControlEnforcement.MutantRecord($"M{i}", outcome, "a"));
        }

        var pop = Result().Population;

        var rec = MutationHarness.Qualification.ControlEnforcement.ReconcilePopulation(ledger, pop);
        rec.Passed.Should().BeTrue(string.Join(" | ", rec.Decisions.Where(d => !d.Passed).Select(d => d.Detail)));
    }

    [Fact]
    public void NC08_DuplicateMutantIdentity_IsRejected()
    {
        // EXPECTED: a duplicated mutant id inflates the population and is refused.
        var ledger = new List<MutationHarness.Qualification.ControlEnforcement.MutantRecord>
        {
            new("M1", "Killed", "a"), new("M1", "Killed", "a"), new("M2", "Survived", "a")
        };
        var pop = new Population { TotalGenerated = 3, Killed = 2, Survived = 1 };

        var rec = MutationHarness.Qualification.ControlEnforcement.ReconcilePopulation(ledger, pop);
        rec.Passed.Should().BeFalse();
        rec.Duplicates.Should().Contain("M1 (x2)");
    }

    [Fact]
    public void NC08_UnmappedOutcome_IsRejectedAsSilentLoss()
    {
        // EXPECTED: an outcome that maps to no canonical state is silent mutant loss.
        var ledger = new List<MutationHarness.Qualification.ControlEnforcement.MutantRecord>
        {
            new("M1", "Killed", "a"), new("M2", "WeirdEngineStatus", "a")
        };
        var pop = new Population { TotalGenerated = 2, Killed = 1, Survived = 1 };

        var rec = MutationHarness.Qualification.ControlEnforcement.ReconcilePopulation(ledger, pop);
        rec.Passed.Should().BeFalse();
        rec.UnmappedOutcomes.Should().Contain("M2:WeirdEngineStatus");
    }

    [Fact]
    public void NC08_PopulationAccountingGap_IsRejected()
    {
        // EXPECTED: classified != generated is a population accounting failure.
        // 3 mutants discovered but only 2 have a terminal classification (M3 vanished
        // from the normalized population) — an unexplained accounting gap.
        var ledger = new List<MutationHarness.Qualification.ControlEnforcement.MutantRecord>
        {
            new("M1", "Killed", "a"), new("M2", "Killed", "a"), new("M3", "Killed", "a")
        };
        var pop = new Population { TotalGenerated = 3, Killed = 2, Survived = 0 };

        var rec = MutationHarness.Qualification.ControlEnforcement.ReconcilePopulation(ledger, pop);
        rec.Passed.Should().BeFalse();
    }

    // ------------------------------------------------------------------ NC-09

    [Fact]
    public void NC09_CompletedAndFullyClassified_IsQualified()
    {
        // EXPECTED: Completed with 13/13 classified passes.
        var d = MutationHarness.Qualification.ControlEnforcement.EnforceCompleteness(
            MutationHarness.Qualification.ControlEnforcement.CampaignTerminalStatus.Completed, 13, 13);
        d.Passed.Should().BeTrue(d.Detail);
    }

    [Fact]
    public void NC09_Interrupted_IsNeverQualified()
    {
        // EXPECTED: an interrupted campaign cannot produce a qualified result.
        var d = MutationHarness.Qualification.ControlEnforcement.EnforceCompleteness(
            MutationHarness.Qualification.ControlEnforcement.CampaignTerminalStatus.Interrupted, 13, 9);
        d.Passed.Should().BeFalse();
        d.Detail.Should().Contain("Interrupted");
    }

    [Fact]
    public void NC09_UnknownStatus_IsNeverQualified()
    {
        // EXPECTED: status must be explicit and terminal.
        var d = MutationHarness.Qualification.ControlEnforcement.EnforceCompleteness(
            MutationHarness.Qualification.ControlEnforcement.CampaignTerminalStatus.Unknown, 13, 13);
        d.Passed.Should().BeFalse();
    }

    [Fact]
    public void NC09_CompletedWithUnclassifiedMutants_IsNeverQualified()
    {
        // EXPECTED: "Completed" with outstanding mutants is still incomplete.
        var d = MutationHarness.Qualification.ControlEnforcement.EnforceCompleteness(
            MutationHarness.Qualification.ControlEnforcement.CampaignTerminalStatus.Completed, 13, 11);
        d.Passed.Should().BeFalse();
        d.Detail.Should().Contain("incomplete campaign");
    }

    [Fact]
    public void NC09_AggregateVerdict_WithholdsQualification_WhenAnyControlFails()
    {
        // EXPECTED: the single choke point refuses to qualify when one control fails,
        // even if the campaign itself is complete.
        var verdict = MutationHarness.Qualification.ControlEnforcement.DecideQualification(
            MutationHarness.Qualification.ControlEnforcement.CampaignTerminalStatus.Completed, 13, 13,
            new[] { ControlDecision.Pass("NC-02", "ok"), ControlDecision.Fail("NC-08", "duplicate") });

        verdict.Qualified.Should().BeFalse();
        verdict.FailedControls.Should().Contain("NC-08");
    }

    // ------------------------------------------------------------------ NC-11

    [Fact]
    public void NC11_ClaimInsideMeasuredScope_IsAccepted()
    {
        // EXPECTED: a claim equal to the measured scope passes.
        var scope = new MutationHarness.Qualification.ControlEnforcement.QualificationScope("P", "Core", "in-process", "1.0.0");
        var d = MutationHarness.Qualification.ControlEnforcement.EnforceScopeContainment(scope, scope);
        d.Passed.Should().BeTrue(d.Detail);
    }

    [Fact]
    public void NC11_BroaderClaim_IsRejectedAsScopeInflation()
    {
        // EXPECTED: promoting to production readiness outside the measured scope fails.
        var measured = new MutationHarness.Qualification.ControlEnforcement.QualificationScope("P", "Core", "in-process", "1.0.0");
        var claimed = new MutationHarness.Qualification.ControlEnforcement.QualificationScope("P", "(all)", "in-process", "1.0.0");
        var d = MutationHarness.Qualification.ControlEnforcement.EnforceScopeContainment(measured, claimed);
        d.Passed.Should().BeFalse();
        d.Detail.Should().Contain("scope inflation");
    }

    // ------------------------------------------------------------------ NC-12

    private static MutationHarness.Qualification.ControlEnforcement.ComparabilityBinding Bind(NormalizedMutationResult r, string env = "test-env")
        => MutationHarness.Qualification.ControlEnforcement.Of(r, "src", "tests", env)
           with { };

    [Fact]
    public void NC12_IdenticalBinding_IsDirectlyComparable()
    {
        // EXPECTED: identical bindings permit a delta claim.
        var a = Bind(Result());
        var b = Bind(Result());
        var d = MutationHarness.Qualification.ControlEnforcement.EnforceComparability(a, b);
        d.Passed.Should().BeTrue(d.Detail);
    }

    [Fact]
    public void NC12_DifferentRevision_IsNotComparable()
    {
        // EXPECTED: a revision change makes a delta claim invalid.
        var a = Bind(Result(sourceRevision: A40));
        var b = Bind(Result(sourceRevision: B40));
        var d = MutationHarness.Qualification.ControlEnforcement.EnforceComparability(a, b);
        d.Passed.Should().BeFalse();
        d.Detail.Should().Contain("SourceRevision differs");
    }

    [Fact]
    public void NC12_DifferentEnvironment_IsNotComparable()
    {
        // EXPECTED: environment drift alone blocks a delta claim.
        var a = Bind(Result(), "windows");
        var b = Bind(Result(), "linux");
        var d = MutationHarness.Qualification.ControlEnforcement.EnforceComparability(a, b);
        d.Passed.Should().BeFalse();
    }

    // ---------------------------------------------------------- score integrity

    [Fact]
    public void ScoreRatios_RecomputeExactlyFromPopulation()
    {
        // EXPECTED: every published ratio is independently recomputable.
        var decisions = MutationHarness.Qualification.ControlEnforcement.VerifyScoreRecomputation(Result());
        decisions.Should().OnlyContain(d => d.Passed, string.Join(" | ", decisions.Where(d => !d.Passed).Select(d => d.Detail)));
    }

    [Fact]
    public void ScoreRatios_TamperedDkr_IsDetected()
    {
        // EXPECTED: a DKR that does not follow from the population is refused.
        var r = Result();
        r.Scores.Dkr = 0.99; // falsely inflated
        var decisions = MutationHarness.Qualification.ControlEnforcement.VerifyScoreRecomputation(r);
        decisions.Should().Contain(d => !d.Passed && d.ControlId == "NC-02");
    }

    [Fact]
    public void ScoreRatios_TamperedDenominator_IsDetected()
    {
        // EXPECTED: a manipulated denominator is refused.
        var r = Result();
        r.Denominator = 100;
        var decisions = MutationHarness.Qualification.ControlEnforcement.VerifyScoreRecomputation(r);
        decisions.Should().Contain(d => !d.Passed && d.Detail.Contains("denominator"));
    }
}