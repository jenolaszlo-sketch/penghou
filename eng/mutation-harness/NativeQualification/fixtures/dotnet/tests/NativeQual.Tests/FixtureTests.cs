using NativeQual;
using Xunit;

namespace NativeQual.Tests;

/// <summary>
/// Independent semantic oracles for the native qualification fixture.
/// Assertions derive from the truth tables in the fixture source, not from the
/// implementation. Uncovered domains are deliberately left uncovered so the
/// native campaign produces genuine survivors.
/// </summary>
public sealed class FixtureTests
{
    [Theory]
    [InlineData(2, 3, 5)]
    [InlineData(-1, 1, 0)]
    [InlineData(0, 0, 0)]
    public void Add_MatchesTruthTable(int a, int b, int expected)
        => Assert.Equal(expected, Calculator.Add(a, b));

    [Theory]
    [InlineData(10, 2, 5)]
    [InlineData(9, 3, 3)]
    public void Divide_MatchesTruthTable(int a, int b, int expected)
        => Assert.Equal(expected, Calculator.Divide(a, b));

    [Fact]
    public void Divide_ZeroDivisor_Throws()
        => Assert.Throws<ArgumentException>(() => Calculator.Divide(1, 0));

    [Theory]
    [InlineData(18, true)]
    [InlineData(25, true)]
    public void IsAdult_MatchesTruthTable(int age, bool expected)
        => Assert.Equal(expected, Calculator.IsAdult(age));

    // NOTE: IsAdult(17) is deliberately NOT asserted, so the >=/<= boundary mutant
    // at 18 survives, and the negative/zero domain of IsAdult is uncovered.

    [Theory]
    [InlineData(0, 5, 10, 5)]
    [InlineData(5, 5, 10, 5)]
    [InlineData(20, 5, 10, 10)]
    public void Clamp_MatchesTruthTable(int v, int lo, int hi, int expected)
        => Assert.Equal(expected, Calculator.Clamp(v, lo, hi));

    [Fact]
    public void Inventory_Add_Then_Contains()
    {
        var inv = new Inventory();
        inv.Add("apple");
        Assert.True(inv.Contains("apple"));
        Assert.Equal(1, inv.Count);
    }

    // NOTE: Inventory.Format() is deliberately NOT asserted, so its mutants survive.
}