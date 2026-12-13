using Xunit;
using MutationQualificationFixture;

namespace MutationQualificationFixture.Tests;

/// <summary>
/// INDEPENDENT SEMANTIC ORACLES.
///
/// Each assertion is derived from the documented truth table in Functions.cs,
/// NOT from the implementation. If the implementation is correct, every test
/// passes. If a defect is introduced, the corresponding test must fail.
///
/// These tests were not generated from the implementation under evaluation.
/// </summary>
public class FixtureOracleTests
{
    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, false)]
    [InlineData(1, true)]
    public void IsPositive_MatchesTruthTable(int n, bool expected)
        => Assert.Equal(expected, Functions.IsPositive(n));

    [Theory]
    [InlineData(0, 5)]
    [InlineData(5, 5)]
    [InlineData(20, 10)]
    public void ClampToRange_MatchesTruthTable(int v, int expected)
        => Assert.Equal(expected, Functions.ClampToRange(v, 5, 10));

    [Theory]
    [InlineData(2, 3, 5)]
    [InlineData(-1, 1, 0)]
    [InlineData(0, 0, 0)]
    public void Add_MatchesTruthTable(int a, int b, int expected)
        => Assert.Equal(expected, Functions.Add(a, b));

    [Fact]
    public void Divide_MatchesTruthTable_Quotient()
    {
        Assert.Equal(5, Functions.Divide(10, 2));
        Assert.Equal(3, Functions.Divide(9, 3));
    }

    [Fact]
    public void Divide_ZeroDivisor_ThrowsArgumentException()
        => Assert.Throws<ArgumentException>(() => Functions.Divide(1, 0));

    [Theory]
    [InlineData("admin", true)]
    [InlineData("user", true)]
    [InlineData("guest", false)]
    [InlineData(null, false)]
    public void CanAccess_MatchesTruthTable(string? role, bool expected)
        => Assert.Equal(expected, Functions.CanAccess(role));

    [Theory]
    [InlineData("idle", "start", "running")]
    [InlineData("running", "stop", "idle")]
    [InlineData("running", "fail", "failed")]
    [InlineData("failed", "reset", "idle")]
    [InlineData("idle", "stop", null)]
    [InlineData("failed", "start", null)]
    public void AdvanceState_MatchesTruthTable(string current, string input, string? expected)
        => Assert.Equal(expected, Functions.AdvanceState(current, input));

    [Fact]
    public async Task CancellableWork_NormalToken_Completes()
        => Assert.True(await Functions.CancellableWorkAsync(CancellationToken.None));

    [Fact]
    public async Task CancellableWork_CancelledToken_ThrowsOperationCanceled()
    {
        var cts = new CancellationTokenSource();
        cts.Cancel();
        await Assert.ThrowsAsync<OperationCanceledException>(
            () => Functions.CancellableWorkAsync(cts.Token));
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 42)]
    public void Reachable_MatchesTruthTable(bool flag, int expected)
        => Assert.Equal(expected, Functions.Reachable(flag));
}