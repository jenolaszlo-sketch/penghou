using FluentAssertions;
using MutationHarness.Governance;
using Xunit;

namespace MutationHarness.Tests.Governance;

/// <summary>
/// Mechanical control-register enforcement (PENGHOU-MUTATION-NATIVE-QUALIFICATION-01).
///
/// These tests exist because the headline control totals of earlier commissions
/// were typed into narrative rather than derived, and two of them were
/// arithmetically wrong. The register is now data; the headline is computed from
/// it here, and any inconsistency is a failed control rather than a footnote.
/// </summary>
public sealed class ControlRegisterTests
{
    private static ControlRegisterFile Register => ControlRegister.Load();

    [Fact]
    public void Register_IsEmbeddedAndReconciles()
    {
        var register = Register;

        register.Controls.Should().NotBeEmpty("a register with no controls cannot be verified");
        register.SchemaVersion.Should().NotBeNullOrEmpty();

        // The headline is DERIVED, never asserted as a constant.
        var totals = ControlRegister.Totals(register);
        totals.Total.Should().Be(register.Controls.Count);
        (totals.Enforced + totals.Partial + totals.Open + totals.PolicyOnly)
            .Should().Be(totals.Total, "classifications are mutually exclusive and collectively exhaustive");
    }

    [Fact]
    public void Register_HeadlineTotals_AreDerivedFromRows()
    {
        var register = Register;
        var totals = ControlRegister.Totals(register);

        var expectedEnforced = register.Controls.Count(c => c.Classification == "E");
        var expectedPartial = register.Controls.Count(c => c.Classification == "P");
        var expectedOpen = register.Controls.Count(c => c.Classification == "O");
        var expectedPolicyOnly = register.Controls.Count(c => c.Classification == "L");

        totals.Enforced.Should().Be(expectedEnforced);
        totals.Partial.Should().Be(expectedPartial);
        totals.Open.Should().Be(expectedOpen);
        totals.PolicyOnly.Should().Be(expectedPolicyOnly);

        // Print the derived headline so commission evidence quotes a computed value.
        Assert.True(totals.Enforced == totals.Total,
            $"every control is expected to be mechanically enforced; derived headline: {totals.Describe()}");
    }

    [Fact]
    public void Register_EveryEnforcedControl_HasAPositiveAndNegativeWitness()
    {
        var register = Register;
        var coverage = ControlRegister.VerifyWitnesses(register, typeof(ControlRegisterTests).Assembly);

        coverage.Complete.Should().BeTrue(
            "an enforced control without executable witnesses is unenforced:\n" +
            string.Join("\n", coverage.Failures));
        coverage.RegisteredWitnesses.Should().BeGreaterThan(0);
    }

    [Fact]
    public void Register_RejectsADuplicatedControlRow()
    {
        var register = Register;
        register.Controls.Add(new ControlDefinition
        {
            Id = register.Controls[0].Id,
            Classification = "E",
            Mechanism = "duplicate"
        });

        var act = () => register.Validate();

        act.Should().Throw<InvalidOperationException>(
            "a duplicated control row must not be silently counted twice");
    }

    [Fact]
    public void Register_RejectsAClassificationOutsideTheVocabulary()
    {
        var register = Register;
        register.Controls[0].Classification = "ENFORCED";

        var act = () => register.Validate();

        act.Should().Throw<InvalidOperationException>(
            "a classification outside E/P/O/L cannot be reconciled into a headline");
    }

    [Fact]
    public void Register_RejectsAnEnforcedControlWithNoMechanism()
    {
        var register = Register;
        register.Controls[0].Mechanism = "  ";

        var act = () => register.Validate();

        act.Should().Throw<InvalidOperationException>(
            "classification 'E' without an executable mechanism is an unsupported claim");
    }

    [Fact]
    public void Register_DetectsARemovedWitness()
    {
        // NC: delete a negative witness name and confirm the register notices it
        // no longer exists in the assembly.
        var register = Register;
        var control = register.Controls.First(c => c.Id == "NC-08");
        control.NegativeWitnesses = new[] { "NC08_NoSuchWitness" };

        var coverage = ControlRegister.VerifyWitnesses(register, typeof(ControlRegisterTests).Assembly);

        coverage.Complete.Should().BeFalse(
            "a register naming a witness that does not exist must fail");
        coverage.Failures.Should().Contain(f => f.Contains("NC08_NoSuchWitness"));
    }

    [Fact]
    public void Register_ExposesTheContractIdentityItEnforces()
    {
        var register = Register;

        register.Contract.Should().Be("PENGHOU-MUTATION-CONTRACT-2026-R1",
            "the register must name the measurement contract it belongs to");
        register.WitnessSuites.Should().NotBeEmpty(
            "the suites carrying mandatory witnesses must be declared, not implied");
    }
}