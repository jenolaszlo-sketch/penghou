using FluentAssertions;
using MutationHarness.Adapters.DefectiveVariants;
using MutationHarness.Normalizer;
using Xunit;

namespace MutationHarness.Tests.Governance;

/// <summary>
/// Executable witnesses for the classification-integrity controls
/// (PENGHOU-MUTATION-NATIVE-QUALIFICATION-01).
///
/// These four controls (NC-01, NC-03, NC-04, NC-05) previously carried only
/// fixture-corpus references such as "DV-FX-08-02". Those references are not
/// executable witnesses: no test resolves them, so their enforcement was a
/// narrative claim. Each control now has at least one positive and one negative
/// witness that runs in the suite, exercised through the production
/// normalizer rather than a reimplementation.
/// </summary>
public sealed class ClassificationIntegrityWitnessTests
{
    private static readonly MutationResultNormalizer Normalizer = new();

    private static DefectiveVariantsResult ResultWith(
        int detected, int undetected, int testErrors, int buildFailures) => new()
        {
            Tool = "defective-variants",
            ToolVersion = "1.0.0",
            TotalVariants = detected + undetected + testErrors + buildFailures,
            Detected = detected,
            Undetected = undetected,
            TestErrors = testErrors,
            BuildFailures = buildFailures,
        };

    // ---------------------------------------------------------------- NC-01

    [Fact]
    public void NC01_EmptyOrFilteredTestRun_IsInfrastructureNeverSurvival()
    {
        // An execution that produced no tests at all is an infrastructure
        // outcome: it cannot be evidence that the mutant survived.
        Normalizer.MapOutcome("defective-variants", "testerror")
            .Should().Be(MutationHarness.Normalizer.CanonicalOutcome.RuntimeError);
    }

    [Fact]
    public void NC01_InfrastructureOutcome_CanNeverMapToSurvival()
    {
        foreach (var outcome in new[] { "testerror", "buildfailure", "", "unknown-outcome" })
        {
            var mapped = Normalizer.MapOutcome("defective-variants", outcome);
            mapped.Should().NotBe(MutationHarness.Normalizer.CanonicalOutcome.Survived,
                $"'{outcome}' is not evidence that a mutant survived");
            mapped.Should().NotBe(MutationHarness.Normalizer.CanonicalOutcome.Killed,
                $"'{outcome}' is not evidence that a mutant was killed");
        }
    }

    [Fact]
    public void NC01_UnmappedOutcome_IsUnknownRatherThanInferred()
    {
        Normalizer.MapOutcome("defective-variants", "who-knows")
            .Should().Be(MutationHarness.Normalizer.CanonicalOutcome.Unknown,
            "an unrecognized outcome must be surfaced, never coerced into a classification");
    }

    // ---------------------------------------------------------------- NC-03

    [Fact]
    public void NC03_SurvivorsRemainVisibleInThePopulation()
    {
        var result = ResultWith(detected: 4, undetected: 2, testErrors: 0, buildFailures: 0);

        var normalized = Normalizer.Normalize(result, "nc03", "cfg");

        normalized.Population.Survived.Should().Be(2,
            "a survived variant must remain visible in the population");
        normalized.Population.TotalGenerated.Should().Be(6);
        normalized.Denominator.Should().Be(6,
            "survivors stay inside the DKR denominator; they are not removed from it");
    }

    [Fact]
    public void NC03_SurvivorsCannotBeHiddenByExclusion()
    {
        var result = ResultWith(detected: 3, undetected: 3, testErrors: 0, buildFailures: 0);

        var normalized = Normalizer.Normalize(result, "nc03-negative", "cfg");

        normalized.Population.Excluded.Should().Be(0,
            "a survivor is not an exclusion; reclassifying survivors as excluded would inflate the score");
        normalized.Population.Survived.Should().Be(3);
        normalized.Scores.Dkr.Should().BeApproximately(0.5, 1e-9);
    }

    // ---------------------------------------------------------------- NC-04

    [Fact]
    public void NC04_InfrastructureFailure_LeavesTheNumeratorUnchanged()
    {
        var result = ResultWith(detected: 0, undetected: 0, testErrors: 3, buildFailures: 0);

        var normalized = Normalizer.Normalize(result, "nc04", "cfg");

        normalized.Population.RuntimeError.Should().Be(3);
        normalized.Population.Killed.Should().Be(0,
            "an infrastructure failure must never be counted as a kill");
        normalized.Denominator.Should().Be(0,
            "infrastructure failures stay outside the DKR denominator");
        normalized.UnresolvedCount.Should().Be(3,
            "unresolved outcomes must remain visible to the operator");
    }

    [Fact]
    public void NC04_InfrastructureFailure_DoesNotLowerTheDenominatorOfRealSurvivors()
    {
        var result = ResultWith(detected: 5, undetected: 5, testErrors: 2, buildFailures: 0);

        var normalized = Normalizer.Normalize(result, "nc04-negative", "cfg");

        // 5 killed / (5 + 5): the two infrastructure failures are neither in the
        // numerator nor in the denominator, but they are still counted.
        normalized.Scores.Dkr.Should().BeApproximately(0.5, 1e-9);
        normalized.Population.TotalGenerated.Should().Be(12);
        (normalized.Population.Killed + normalized.Population.Survived +
         normalized.Population.RuntimeError).Should().Be(12);
    }

    // ---------------------------------------------------------------- NC-05

    [Fact]
    public void NC05_NoEquivalenceJudgementIsPerformed()
    {
        var result = ResultWith(detected: 2, undetected: 4, testErrors: 1, buildFailures: 0);

        var normalized = Normalizer.Normalize(result, "nc05", "cfg");

        normalized.Population.EquivalentSuspected.Should().Be(0,
            "the harness does not decide whether a survivor is an equivalent mutant");
        normalized.Population.EquivalentProven.Should().Be(0,
            "the harness does not decide whether a survivor is an equivalent mutant");
    }

    [Fact]
    public void NC05_ASurvivedVariantIsReportedAsSurvived_NotEquivalent()
    {
        var result = ResultWith(detected: 0, undetected: 1, testErrors: 0, buildFailures: 0);

        var normalized = Normalizer.Normalize(result, "nc05-negative", "cfg");

        normalized.Population.Survived.Should().Be(1);
        normalized.Population.EquivalentSuspected.Should().Be(0);
        normalized.Population.EquivalentProven.Should().Be(0);
    }

    // ------------------------------------------------- shared accounting rule

    [Fact]
    public void EveryClassifiedOutcome_IsAccountedFor()
    {
        // Whatever the outcome mix, the canonical population must account for
        // every variant exactly once. This is the accounting rule NC-08 enforces
        // on the ledger, asserted here at the normalizer boundary.
        var mixes = new[]
        {
            ResultWith(1, 0, 0, 0),
            ResultWith(0, 1, 0, 0),
            ResultWith(0, 0, 1, 0),
            ResultWith(0, 0, 0, 1),
            ResultWith(3, 4, 5, 6)
        };

        foreach (var mix in mixes)
        {
            var normalized = Normalizer.Normalize(mix, "accounting", "cfg");
            var accounted = normalized.Population.Killed + normalized.Population.Survived +
                            normalized.Population.TimedOut + normalized.Population.NoCoverage +
                            normalized.Population.CompileError + normalized.Population.RuntimeError +
                            normalized.Population.Excluded + normalized.Population.Cancelled +
                            normalized.Population.EquivalentSuspected + normalized.Population.EquivalentProven +
                            normalized.Population.Unknown;

            accounted.Should().Be(normalized.Population.TotalGenerated,
                $"population accounting for {mix.TotalVariants} variants");
        }
    }
}