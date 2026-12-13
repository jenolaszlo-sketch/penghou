using System.Text.Json;

namespace MutationHarness.NativeQualification;

/// <summary>
/// Explicit classification of a native engine execution outcome.
///
/// RL-02 root cause: the reusable qualification workflow tolerated exit statuses
/// 0, 1 and 2 uniformly for every engine, and invoked Stryker.NET with no
/// arguments. That engine exits <c>1</c> with "No .csproj or .fsproj file found"
/// when the target is not discoverable from the working directory — an
/// EXECUTION FAILURE — which the tolerance then accepted as a legitimate
/// score-threshold break. The run failed one step later at report location, far
/// from its cause and with no classification, so an engine that never ran could
/// not be distinguished from one that ran and broke a threshold.
///
/// The classification here is engine-specific, total, and testable without a
/// workflow: every (engine, exit status, evidence state) triple maps to exactly
/// one canonical outcome, and unmapped combinations fail closed as execution
/// failures rather than being tolerated.
/// </summary>
public static class EngineOutcome
{
    /// <summary>Canonical outcomes. Uses the repository's existing governance vocabulary.</summary>
    public enum Outcome
    {
        /// <summary>The engine ran and produced genuine evidence.</summary>
        ExecutionSuccess,

        /// <summary>The engine ran and produced evidence, but the policy was not met.</summary>
        PolicyRejection,

        /// <summary>The engine could not run, or crashed.</summary>
        ExecutionFailure,

        /// <summary>The engine exited without producing the required report.</summary>
        EvidenceMissing,

        /// <summary>The report exists but is empty or not valid JSON.</summary>
        EvidenceInvalid,

        /// <summary>The engine/platform combination is not qualified.</summary>
        Unsupported,

        /// <summary>The run was cancelled, interrupted or timed out.</summary>
        Incomplete,

        /// <summary>An environment or tooling failure occurred.</summary>
        InfrastructureFailure
    }

    /// <summary>Documented exit semantics for each supported engine.</summary>
    public static IReadOnlyDictionary<string, IReadOnlyDictionary<int, Outcome>> EngineExitSemantics { get; } =
        new Dictionary<string, IReadOnlyDictionary<int, Outcome>>(StringComparer.Ordinal)
        {
            ["stryker-dotnet"] = new Dictionary<int, Outcome>
            {
                [0] = Outcome.ExecutionSuccess,
                // 1 = the mutation score fell below the engine's own break threshold.
                [1] = Outcome.PolicyRejection,
                // 2 = the initial (unmutated) test run failed.
                [2] = Outcome.PolicyRejection
            },
            ["stryker-js"] = new Dictionary<int, Outcome>
            {
                [0] = Outcome.ExecutionSuccess,
                [1] = Outcome.PolicyRejection
            },
            ["cargo-mutants"] = new Dictionary<int, Outcome>
            {
                [0] = Outcome.ExecutionSuccess,
                // cargo-mutants exits 2 when mutants survive: its CI gate, not a failure.
                [2] = Outcome.PolicyRejection
            }
        };

    /// <summary>
    /// Classifies an engine execution. The evidence state is authoritative: when the
    /// required report is absent or invalid, the outcome is an evidence outcome
    /// regardless of the exit status, so a non-zero exit can never be reinterpreted
    /// as a policy rejection when nothing was actually produced.
    /// </summary>
    public static Outcome Classify(
        string engine,
        int exitStatus,
        EvidenceState evidence)
    {
        if (!EngineExitSemantics.TryGetValue(engine, out var semantics))
        {
            return Outcome.Unsupported;
        }

        switch (evidence)
        {
            case EvidenceState.Missing:
                return Outcome.EvidenceMissing;

            case EvidenceState.EmptyOrInvalid:
                return Outcome.EvidenceInvalid;

            case EvidenceState.Present:
                break;

            default:
                throw new ArgumentOutOfRangeException(nameof(evidence), evidence, null);
        }

        if (!semantics.TryGetValue(exitStatus, out var outcome))
        {
            // Fail closed: an exit status with no documented meaning is an execution
            // failure, never a tolerated outcome.
            return Outcome.ExecutionFailure;
        }

        return outcome;
    }

    /// <summary>True when the outcome permits the qualification pipeline to continue.</summary>
    public static bool IsContinuable(Outcome outcome) =>
        outcome is Outcome.ExecutionSuccess or Outcome.PolicyRejection;

    /// <summary>True when the outcome is a qualification result rather than an execution defect.</summary>
    public static bool IsQualificationResult(Outcome outcome) =>
        outcome is Outcome.PolicyRejection;

    /// <summary>
    /// Builds the execution manifest recorded alongside the evidence.
    /// </summary>
    public static string BuildManifest(
        string engine,
        int exitStatus,
        EvidenceState evidence,
        string reportPath,
        string reportSha256,
        string reason)
    {
        var outcome = Classify(engine, exitStatus, evidence);

        var manifest = new
        {
            engine,
            engineExitStatus = exitStatus,
            evidence = evidence.ToString(),
            outcome = outcome.ToString(),
            reason,
            report = reportPath,
            reportSha256
        };

        return JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true });
    }
}

/// <summary>State of the engine's required evidence artifact.</summary>
public enum EvidenceState
{
    /// <summary>The report is present and non-empty.</summary>
    Present,

    /// <summary>No report was found.</summary>
    Missing,

    /// <summary>The report exists but is empty or not valid JSON.</summary>
    EmptyOrInvalid
}