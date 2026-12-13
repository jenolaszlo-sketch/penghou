using FluentAssertions;
using MutationHarness.Normalizer;
using Xunit;

namespace MutationHarness.Tests.Normalizer;

public class CanonicalOutcomeTests
{
    [Theory]
    [InlineData(CanonicalOutcome.Killed, true, true)]
    [InlineData(CanonicalOutcome.Survived, false, true)]
    [InlineData(CanonicalOutcome.TimedOut, false, false)]
    [InlineData(CanonicalOutcome.NoCoverage, false, false)]
    [InlineData(CanonicalOutcome.CompileError, false, false)]
    [InlineData(CanonicalOutcome.RuntimeError, false, false)]
    [InlineData(CanonicalOutcome.Excluded, false, false)]
    [InlineData(CanonicalOutcome.Cancelled, false, false)]
    [InlineData(CanonicalOutcome.EquivalentSuspected, false, false)]
    [InlineData(CanonicalOutcome.EquivalentProven, false, false)]
    [InlineData(CanonicalOutcome.Unknown, false, false)]
    public void Outcome_Classification_MatchesContract(CanonicalOutcome outcome, bool expectedKill, bool expectedInDenominator)
    {
        outcome.CountsAsKill().Should().Be(expectedKill);
        outcome.InDkrDenominator().Should().Be(expectedInDenominator);
        outcome.ExcludedFromDkr().Should().Be(!expectedInDenominator);
    }

    [Theory]
    [InlineData(CanonicalOutcome.TimedOut, true)]
    [InlineData(CanonicalOutcome.RuntimeError, true)]
    [InlineData(CanonicalOutcome.Unknown, true)]
    [InlineData(CanonicalOutcome.Killed, false)]
    [InlineData(CanonicalOutcome.Survived, false)]
    [InlineData(CanonicalOutcome.NoCoverage, false)]
    [InlineData(CanonicalOutcome.CompileError, false)]
    [InlineData(CanonicalOutcome.Excluded, false)]
    [InlineData(CanonicalOutcome.Cancelled, false)]
    [InlineData(CanonicalOutcome.EquivalentSuspected, false)]
    [InlineData(CanonicalOutcome.EquivalentProven, false)]
    public void InfrastructureIssue_Detection(CanonicalOutcome outcome, bool expectedInfrastructure)
    {
        outcome.IsInfrastructureIssue().Should().Be(expectedInfrastructure);
    }
}

public class PopulationTests
{
    [Fact]
    public void Population_Validation_PassesForValidData()
    {
        var pop = new Population
        {
            TotalGenerated = 100,
            Killed = 60,
            Survived = 30,
            TimedOut = 5,
            NoCoverage = 3,
            CompileError = 2,
            Excluded = 0
        };

        var result = pop.Validate();
        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public void Population_Validation_FailsForNegativeCounts()
    {
        var pop = new Population
        {
            TotalGenerated = 100,
            Killed = -1
        };

        var result = pop.Validate();
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.Contains("Killed"));
    }

    [Fact]
    public void Population_Validation_FailsWhenClassifiedExceedsGenerated()
    {
        var pop = new Population
        {
            TotalGenerated = 100,
            Killed = 60,
            Survived = 50 // Total = 110 > 100
        };

        var result = pop.Validate();
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.Contains("exceeds"));
    }

    [Fact]
    public void DkrDenominator_IsKilledPlusSurvived()
    {
        var pop = new Population
        {
            Killed = 60,
            Survived = 30,
            TimedOut = 5,
            NoCoverage = 3,
            CompileError = 2
        };

        pop.DkrDenominator.Should().Be(90); // 60 + 30
    }

    [Fact]
    public void UnresolvedCount_IsTimeoutPlusRuntimeErrorPlusUnknown()
    {
        var pop = new Population
        {
            TimedOut = 5,
            RuntimeError = 2,
            Unknown = 1,
            NoCoverage = 3
        };

        pop.UnresolvedCount.Should().Be(8); // 5 + 2 + 1
    }

    [Fact]
    public void FromCounts_CreatesCorrectPopulation()
    {
        var counts = new Dictionary<CanonicalOutcome, int>
        {
            [CanonicalOutcome.Killed] = 50,
            [CanonicalOutcome.Survived] = 30,
            [CanonicalOutcome.TimedOut] = 10,
            [CanonicalOutcome.NoCoverage] = 5
        };

        var pop = Population.FromCounts(counts, 100);

        pop.Killed.Should().Be(50);
        pop.Survived.Should().Be(30);
        pop.TimedOut.Should().Be(10);
        pop.NoCoverage.Should().Be(5);
        pop.TotalGenerated.Should().Be(100);
    }
}

public class CanonicalScoresTests
{
    [Fact]
    public void Dkr_CalculatesCorrectly()
    {
        var pop = new Population { Killed = 75, Survived = 25 };
        var scores = CanonicalScores.FromPopulation(pop, 75.0, "test");

        scores.Dkr.Should().Be(0.75); // 75 / (75 + 25)
    }

    [Fact]
    public void Dkr_ZeroWhenNoKilledOrSurvived()
    {
        var pop = new Population { Killed = 0, Survived = 0 };
        var scores = CanonicalScores.FromPopulation(pop, 0, "test");

        scores.Dkr.Should().Be(0.0);
    }

    [Fact]
    public void RawKillRatio_CalculatesCorrectly()
    {
        var pop = new Population { TotalGenerated = 100, Killed = 60 };
        var scores = CanonicalScores.FromPopulation(pop, 60.0, "test");

        scores.RawKillRatio.Should().Be(0.60); // 60 / 100
    }

    [Fact]
    public void DetectionRate_CalculatesCorrectly()
    {
        var pop = new Population { Killed = 60, Survived = 30, NoCoverage = 10 };
        var scores = CanonicalScores.FromPopulation(pop, 60.0, "test");

        scores.DetectionRate.Should().BeApproximately(0.60, 0.001); // 60 / (60 + 30 + 10)
    }

    [Fact]
    public void TimeoutRate_CalculatesCorrectly()
    {
        var pop = new Population { TotalGenerated = 100, TimedOut = 5 };
        var scores = CanonicalScores.FromPopulation(pop, 0, "test");

        scores.TimeoutRate.Should().Be(0.05); // 5 / 100
    }

    [Fact]
    public void ExclusionRate_CalculatesCorrectly()
    {
        var pop = new Population { TotalGenerated = 100, Excluded = 10 };
        var scores = CanonicalScores.FromPopulation(pop, 0, "test");

        scores.ExclusionRate.Should().Be(0.10); // 10 / 100
    }

    [Fact]
    public void InfrastructureFailureRate_CalculatesCorrectly()
    {
        var pop = new Population { TotalGenerated = 100, RuntimeError = 3 };
        var scores = CanonicalScores.FromPopulation(pop, 0, "test");

        scores.InfrastructureFailureRate.Should().Be(0.03); // 3 / 100
    }
}