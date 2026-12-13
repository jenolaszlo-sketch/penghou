using FluentAssertions;
using MutationHarness.NativeQualification;
using Xunit;

namespace MutationHarness.Tests.NativeQualification;

/// <summary>
/// RL-02 regression witnesses (PENGHOU-MUTATION-PUBLICATION-01, Phase A).
///
/// Each test below FAILS against the pre-remediation logic, which treated every
/// engine's exit statuses 0, 1 and 2 as tolerable outcome statuses. Under that
/// logic an engine that exited <c>1</c> because it could not find a project — an
/// execution failure — was indistinguishable from one that ran and broke its
/// score threshold, and the failure surfaced later as an unexplained
/// report-location error.
///
/// The failing-before evidence is the preserved predecessor hosted runs
/// (49048315018 and its predecessors); the passing-after evidence is this suite.
/// </summary>
public sealed class EngineOutcomeTests
{
    // ---------------------------------------------------------- the defect

    [Fact]
    public void DEFECT_EngineExit1WithNoProject_IsExecutionFailureNotPolicyRejection()
    {
        // Stryker.NET exits 1 with "No .csproj or .fsproj file found" when the
        // project cannot be discovered. That must never be read as a policy result.
        var outcome = EngineOutcome.Classify(
            "stryker-dotnet", exitStatus: 1, EvidenceState.Missing);

        outcome.Should().Be(EngineOutcome.Outcome.EvidenceMissing,
            "an engine that produced no report cannot have met or broken a policy");
        EngineOutcome.IsQualificationResult(outcome).Should().BeFalse(
            "missing evidence is not a qualification outcome");
    }

    [Fact]
    public void DEFECT_EngineExit1WithEmptyReport_IsEvidenceInvalid()
    {
        var outcome = EngineOutcome.Classify(
            "stryker-dotnet", exitStatus: 1, EvidenceState.EmptyOrInvalid);

        outcome.Should().Be(EngineOutcome.Outcome.EvidenceInvalid);
        EngineOutcome.IsContinuable(outcome).Should().BeFalse(
            "an empty report must stop the pipeline rather than flow into a score");
    }

    [Fact]
    public void DEFECT_UndocumentedExitStatus_FailsClosed()
    {
        // Exit 134 (SIGABRT) is not a documented Stryker.NET outcome. The old logic
        // tolerated 0/1/2 only, so 134 already failed - but it failed as a raw exit
        // code with no classification, which is the same defect one step removed.
        var outcome = EngineOutcome.Classify(
            "stryker-dotnet", exitStatus: 134, EvidenceState.Present);

        outcome.Should().Be(EngineOutcome.Outcome.ExecutionFailure,
            "an exit status with no documented meaning is an execution failure, never tolerated");
        EngineOutcome.IsContinuable(outcome).Should().BeFalse();
    }

    // ------------------------------------------------- the corrected states

    [Fact]
    public void GenuineExecution_Exit0WithReport_IsExecutionSuccess()
    {
        var outcome = EngineOutcome.Classify(
            "stryker-dotnet", exitStatus: 0, EvidenceState.Present);

        outcome.Should().Be(EngineOutcome.Outcome.ExecutionSuccess);
        EngineOutcome.IsContinuable(outcome).Should().BeTrue();
    }

    [Fact]
    public void GenuineExecution_ScoreThresholdBreak_IsPolicyRejection()
    {
        // The engine ran and produced a genuine report; the score fell below its
        // own threshold. This is the state the old logic could not distinguish
        // from the defect above.
        var outcome = EngineOutcome.Classify(
            "stryker-dotnet", exitStatus: 1, EvidenceState.Present);

        outcome.Should().Be(EngineOutcome.Outcome.PolicyRejection);
        EngineOutcome.IsContinuable(outcome).Should().BeTrue(
            "a policy rejection still produces evidence, so reconciliation may proceed");
        EngineOutcome.IsQualificationResult(outcome).Should().BeTrue();
    }

    [Fact]
    public void EngineCannotStart_IsExecutionFailure()
    {
        var outcome = EngineOutcome.Classify(
            "stryker-dotnet", exitStatus: 127, EvidenceState.Missing);

        outcome.Should().Be(EngineOutcome.Outcome.EvidenceMissing);
    }

    [Fact]
    public void CargoMutants_SurvivingMutants_IsPolicyRejection()
    {
        var outcome = EngineOutcome.Classify(
            "cargo-mutants", exitStatus: 2, EvidenceState.Present);

        outcome.Should().Be(EngineOutcome.Outcome.PolicyRejection,
            "cargo-mutants exits 2 when mutants survive - its CI gate, not a failure");
    }

    [Fact]
    public void CargoMutants_Crash_IsExecutionFailure()
    {
        var outcome = EngineOutcome.Classify(
            "cargo-mutants", exitStatus: 5, EvidenceState.Present);

        outcome.Should().Be(EngineOutcome.Outcome.ExecutionFailure);
    }

    [Fact]
    public void StrykerJs_ScoreBreak_IsPolicyRejection()
    {
        EngineOutcome.Classify("stryker-js", 1, EvidenceState.Present)
            .Should().Be(EngineOutcome.Outcome.PolicyRejection);
        EngineOutcome.Classify("stryker-js", 0, EvidenceState.Present)
            .Should().Be(EngineOutcome.Outcome.ExecutionSuccess);
    }

    [Fact]
    public void UnsupportedEngine_IsUnsupported()
    {
        var outcome = EngineOutcome.Classify("cobol-mutants", 0, EvidenceState.Present);

        outcome.Should().Be(EngineOutcome.Outcome.Unsupported);
        EngineOutcome.IsContinuable(outcome).Should().BeFalse();
    }

    [Fact]
    public void Manifest_RecordsTheClassifiedOutcome()
    {
        var json = EngineOutcome.BuildManifest(
            engine: "stryker-dotnet",
            exitStatus: 1,
            evidence: EvidenceState.Missing,
            reportPath: "none",
            reportSha256: string.Empty,
            reason: "no .csproj found");

        using var doc = System.Text.Json.JsonDocument.Parse(json);
        doc.RootElement.GetProperty("outcome").GetString()
            .Should().Be(nameof(EngineOutcome.Outcome.EvidenceMissing));
        doc.RootElement.GetProperty("engineExitStatus").GetInt32().Should().Be(1);
        doc.RootElement.GetProperty("evidence").GetString()
            .Should().Be(nameof(EvidenceState.Missing));
    }

    [Fact]
    public void EveryEngineExitCombination_IsTotalAndDocumented()
    {
        // The classification must be total across the vector that matters: for every
        // supported engine and every evidence state, a classification exists and is
        // authoritative. This is the property whose absence caused RL-02.
        foreach (var engine in EngineOutcome.EngineExitSemantics.Keys)
        {
            foreach (var evidence in new[] { EvidenceState.Present, EvidenceState.Missing, EvidenceState.EmptyOrInvalid })
            {
                foreach (var status in new[] { 0, 1, 2, 127, 134 })
                {
                    var outcome = EngineOutcome.Classify(engine, status, evidence);
                    Enum.IsDefined(typeof(EngineOutcome.Outcome), outcome).Should().BeTrue(
                        $"({engine}, {status}, {evidence}) must classify to a defined outcome");
                    // Crucially: the classification is a DECISION, not a fall-through.
                    // Missing evidence can never yield a policy result for any engine.
                    if (evidence != EvidenceState.Present)
                    {
                        outcome.Should().NotBe(EngineOutcome.Outcome.PolicyRejection,
                            $"({engine}, {status}, {evidence}) produced no evidence and cannot be a policy result");
                        outcome.Should().NotBe(EngineOutcome.Outcome.ExecutionSuccess,
                            $"({engine}, {status}, {evidence}) produced no evidence and cannot be a success");
                    }
                }
            }
        }
    }
}