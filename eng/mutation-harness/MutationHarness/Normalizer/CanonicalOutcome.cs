namespace MutationHarness.Normalizer;

/// <summary>
/// Canonical mutation outcome classification per PENGHOU-MUTATION-CONTRACT-2026-R1.
/// Every mutation tool MUST map its native outcomes to these canonical classifications.
/// </summary>
public enum CanonicalOutcome
{
    /// <summary>
    /// Test suite failed as expected for the mutation (KILLED).
    /// </summary>
    Killed,

    /// <summary>
    /// Test suite passed despite the mutation (SURVIVED).
    /// </summary>
    Survived,

    /// <summary>
    /// Test execution exceeded timeout threshold (TIMED_OUT).
    /// Does not count as kill — indicates infrastructure/configuration issue.
    /// </summary>
    TimedOut,

    /// <summary>
    /// No test executed the mutated code (NO_COVERAGE).
    /// Does not count as kill — indicates test gap.
    /// </summary>
    NoCoverage,

    /// <summary>
    /// Mutant code failed to compile (COMPILE_ERROR).
    /// Excluded from DKR denominator.
    /// </summary>
    CompileError,

    /// <summary>
    /// Test infrastructure failure, not test failure (RUNTIME_ERROR).
    /// Does not count as kill — indicates harness reliability issue.
    /// </summary>
    RuntimeError,

    /// <summary>
    /// Mutant explicitly excluded from campaign (EXCLUDED).
    /// Excluded from DKR denominator.
    /// </summary>
    Excluded,

    /// <summary>
    /// Campaign cancelled or mutant not executed (CANCELLED).
    /// Excluded from DKR denominator.
    /// </summary>
    Cancelled,

    /// <summary>
    /// Mutant cannot be killed by any test — suspected equivalent (EQUIVALENT_SUSPECTED).
    /// Excluded from DKR denominator.
    /// </summary>
    EquivalentSuspected,

    /// <summary>
    /// Mutant mathematically proven equivalent (EQUIVALENT_PROVEN).
    /// Excluded from DKR denominator.
    /// </summary>
    EquivalentProven,

    /// <summary>
    /// Outcome not classifiable by harness (UNKNOWN).
    /// Excluded from DKR denominator.
    /// </summary>
    Unknown
}

/// <summary>
/// Extension methods for CanonicalOutcome.
/// </summary>
public static class CanonicalOutcomeExtensions
{
    /// <summary>
    /// Determines if this outcome counts as a kill for DKR calculation.
    /// </summary>
    public static bool CountsAsKill(this CanonicalOutcome outcome)
    {
        return outcome == CanonicalOutcome.Killed;
    }

    /// <summary>
    /// Determines if this outcome is included in the DKR denominator (Killed + Survived).
    /// </summary>
    public static bool InDkrDenominator(this CanonicalOutcome outcome)
    {
        return outcome == CanonicalOutcome.Killed || outcome == CanonicalOutcome.Survived;
    }

    /// <summary>
    /// Determines if this outcome is excluded from DKR calculation.
    /// </summary>
    public static bool ExcludedFromDkr(this CanonicalOutcome outcome)
    {
        return !outcome.InDkrDenominator();
    }

    /// <summary>
    /// Determines if this outcome represents an infrastructure/environment issue.
    /// </summary>
    public static bool IsInfrastructureIssue(this CanonicalOutcome outcome)
    {
        return outcome == CanonicalOutcome.TimedOut ||
               outcome == CanonicalOutcome.RuntimeError ||
               outcome == CanonicalOutcome.Unknown;
    }
}