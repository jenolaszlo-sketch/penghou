using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using MutationHarness.Normalizer;

namespace MutationHarness.Qualification;

/// <summary>
/// Mechanical enforcement of the mandatory false-assurance controls that were
/// previously policy-only, partial or open: NC-06, NC-08, NC-09, NC-10
/// (residual), NC-11 and NC-12.
///
/// Every method here returns a DECISION, not a suggestion. Callers cannot
/// proceed to qualification without consuming that decision.
/// </summary>
public static class ControlEnforcement
{
    // ---------------------------------------------------------------- NC-06

    /// <summary>
    /// Identity bound to everything a measurement depends on. A result is stale
    /// when any bound dimension differs from the campaign's own binding.
    /// </summary>
    public sealed record SourceFingerprint(
        string SourceRevision,
        string Tool,
        string ToolVersion,
        string ConfigurationIdentity,
        string ExecutionEnvironment)
    {
        public string Compute()
        {
            var raw = string.Join("|", SourceRevision, Tool, ToolVersion, ConfigurationIdentity, ExecutionEnvironment);
            var hash = SHA256.HashData(Encoding.UTF8.GetBytes(raw));
            return "fp:" + Convert.ToHexString(hash).ToLowerInvariant();
        }

        public static SourceFingerprint From(NormalizedMutationResult result, string executionEnvironment)
            => new(
                result.CampaignIdentity?.SourceRevision ?? string.Empty,
                result.Tool,
                result.ToolVersion,
                result.ConfigurationIdentity,
                executionEnvironment);
    }

    /// <summary>
    /// NC-06: a report generated against a different source identity is rejected.
    /// Previously: no enforcement existed at all.
    /// </summary>
    public static ControlDecision EnforceSourceFreshness(
        string declaredFingerprint,
        NormalizedMutationResult result,
        string executionEnvironment)
    {
        var actual = SourceFingerprint.From(result, executionEnvironment).Compute();
        if (string.Equals(actual, declaredFingerprint, StringComparison.Ordinal))
            return ControlDecision.Pass("NC-06", $"source fingerprint matches ({actual})");

        return ControlDecision.Fail("NC-06",
            $"stale-source: declared fingerprint {declaredFingerprint} but the result is bound to {actual}; " +
            "the report was generated against a different source revision, tool, configuration or environment");
    }

    /// <summary>
    /// NC-10 (residual): a stale but identically-named artifact is detected by
    /// binding the artifact's own content digest to the fingerprint, rather than
    /// trusting the file name or the fact that a process answered.
    /// </summary>
    public static ControlDecision EnforceArtifactFreshness(
        string declaredArtifactSha256,
        string actualArtifactSha256,
        string artifactLabel)
    {
        var a = (declaredArtifactSha256 ?? string.Empty).Trim().ToLowerInvariant();
        var b = (actualArtifactSha256 ?? string.Empty).Trim().ToLowerInvariant();

        if (a.Length == 0 || b.Length == 0)
            return ControlDecision.Fail("NC-10",
                $"artifact identity for '{artifactLabel}' is missing; content digest binding is mandatory and its absence is an infrastructure failure");

        if (a == b)
            return ControlDecision.Pass("NC-10", $"artifact '{artifactLabel}' content digest matches ({b[..12]}…)");

        return ControlDecision.Fail("NC-10",
            $"artifact '{artifactLabel}' content digest mismatch: declared {a[..12]}…, observed {b[..12]}…; " +
            "a stale or wrong artifact may have been executed");
    }

    // ---------------------------------------------------------------- NC-08

    /// <summary>Mutant ledger entry; the ledger is the raw, pre-normalization record.</summary>
    public sealed record MutantRecord(string MutantId, string Outcome, string? SourceRevision);

    /// <summary>
    /// NC-08: duplicate mutant identity inflates the population. Reconciles the
    /// ledger: every discovered mutant must have exactly one terminal disposition.
    /// </summary>
    public static PopulationReconciliation ReconcilePopulation(
        IReadOnlyList<MutantRecord> ledger,
        Population population)
    {
        var duplicates = ledger
            .GroupBy(m => m.MutantId, StringComparer.Ordinal)
            .Where(g => g.Count() > 1)
            .Select(g => $"{g.Key} (x{g.Count()})")
            .ToList();

        var distinct = ledger.Select(m => m.MutantId).Distinct(StringComparer.Ordinal).Count();

        // Every ledger entry must map onto exactly one canonical terminal state.
        var unmapped = ledger
            .Where(m => !Enum.TryParse<CanonicalOutcome>(m.Outcome, ignoreCase: true, out _))
            .Select(m => $"{m.MutantId}:{m.Outcome}")
            .ToList();

        // Population must account for the discovered population exactly once.
        var accounted = population.TotalClassified;
        var discovered = population.TotalGenerated;

        var decisions = new List<ControlDecision>();

        decisions.Add(duplicates.Count == 0
            ? ControlDecision.Pass("NC-08", $"no duplicate mutant identities across {ledger.Count} ledger entries")
            : ControlDecision.Fail("NC-08",
                $"duplicate mutant identity inflates the population: {string.Join(", ", duplicates)}"));

        decisions.Add(unmapped.Count == 0
            ? ControlDecision.Pass("NC-08", "every ledger entry maps to a canonical outcome")
            : ControlDecision.Fail("NC-08",
                $"silent mutant loss: unmapped outcomes {string.Join(", ", unmapped)}"));

        decisions.Add(distinct == discovered
            ? ControlDecision.Pass("NC-08", $"discovered distinct mutants ({distinct}) equals reported total ({discovered})")
            : ControlDecision.Fail("NC-08",
                $"population mismatch: {distinct} distinct ledger mutants but totalGenerated reports {discovered}"));

        decisions.Add(accounted == discovered
            ? ControlDecision.Pass("NC-08", $"accounted population ({accounted}) equals discovered population ({discovered})")
            : ControlDecision.Fail("NC-08",
                $"population accounting gap: {accounted} classified vs {discovered} generated"));

        return new PopulationReconciliation(ledger.Count, distinct, duplicates, unmapped, decisions);
    }

    public sealed record PopulationReconciliation(
        int LedgerEntries,
        int DistinctMutants,
        IReadOnlyList<string> Duplicates,
        IReadOnlyList<string> UnmappedOutcomes,
        IReadOnlyList<ControlDecision> Decisions)
    {
        public bool Passed => Decisions.All(d => d.Passed);
    }

    // ---------------------------------------------------------------- NC-09

    /// <summary>Campaign terminal status. An interrupted campaign is never complete.</summary>
    public enum CampaignTerminalStatus
    {
        Completed,
        Interrupted,
        Failed,
        Cancelled,
        Unknown
    }

    /// <summary>
    /// NC-09: an incomplete campaign must never produce a qualified success.
    /// </summary>
    public static ControlDecision EnforceCompleteness(
        CampaignTerminalStatus status,
        int discovered,
        int classified)
    {
        if (status == CampaignTerminalStatus.Interrupted)
            return ControlDecision.Fail("NC-09",
                "campaign status is Interrupted; an incomplete campaign cannot produce a qualified result (explicitly provisional at best)");

        if (status == CampaignTerminalStatus.Cancelled)
            return ControlDecision.Fail("NC-09",
                "campaign status is Cancelled; an incomplete campaign cannot produce a qualified result");

        if (status == CampaignTerminalStatus.Failed)
            return ControlDecision.Fail("NC-09",
                "campaign status is Failed; a failed campaign cannot produce a qualified result");

        if (status == CampaignTerminalStatus.Unknown)
            return ControlDecision.Fail("NC-09",
                "campaign status is Unknown; status must be explicit and terminal before qualification");

        // Completeness of accounting.
        if (classified != discovered)
            return ControlDecision.Fail("NC-09",
                $"incomplete population: {classified} of {discovered} mutants classified; " +
                $"the {discovered - classified} outstanding mutants make this an incomplete campaign");

        // No outstanding unresolved outcome may remain.
        return ControlDecision.Pass("NC-09",
            $"campaign status Completed and all {discovered} mutants have a terminal classification");
    }

    /// <summary>
    /// A qualified claim is permitted only when EVERY mandatory control passes and
    /// the campaign is complete. This is the single aggregation choke point.
    /// </summary>
    public static QualificationVerdict DecideQualification(
        CampaignTerminalStatus status,
        int discovered,
        int classified,
        IEnumerable<ControlDecision> controlDecisions)
    {
        var decisions = controlDecisions.ToList();
        var completeness = EnforceCompleteness(status, discovered, classified);
        var all = decisions.Append(completeness).ToList();
        var failed = all.Where(d => !d.Passed).ToList();

        return new QualificationVerdict(
            Qualified: failed.Count == 0,
            Decisions: all,
            FailedControls: failed.Select(f => f.ControlId).Distinct().ToList());
    }

    public sealed record QualificationVerdict(
        bool Qualified,
        IReadOnlyList<ControlDecision> Decisions,
        IReadOnlyList<string> FailedControls);

    // ---------------------------------------------------------------- NC-11

    /// <summary>
    /// NC-11: a valid mutation score must not be promoted to a broader claim.
    /// Every result carries the scope it was measured in; a claim outside that
    /// scope is mechanically refused.
    /// </summary>
    public sealed record QualificationScope(
        string ProjectId,
        string Component,
        string ExecutionBoundary,
        string MeasurementContractVersion)
    {
        public string Id => $"{ProjectId}/{Component}@{ExecutionBoundary}#{MeasurementContractVersion}";
    }

    /// <summary>
    /// NC-11 enforcement: reports the scope a result may support, and rejects any
    /// claim that exceeds it.
    /// </summary>
    public static ControlDecision EnforceScopeContainment(
        QualificationScope measured,
        QualificationScope claimed)
    {
        if (string.Equals(measured.Id, claimed.Id, StringComparison.Ordinal))
            return ControlDecision.Pass("NC-11", $"claim is contained in the measured scope ({measured.Id})");

        // A production-readiness claim is only permitted inside the measured scope.
        return ControlDecision.Fail("NC-11",
            $"scope inflation: result was measured in '{measured.Id}' but is claimed for '{claimed.Id}'; " +
            "a mutation score is evidence about its own measured scope only, never a production-readiness claim");
    }

    /// <summary>
    /// Convenience: the only scope a mutation result may ever claim.
    /// </summary>
    public static QualificationScope ScopeOf(NormalizedMutationResult result, string boundary, string contractVersion)
        => new(
            result.CampaignIdentity?.ProjectId ?? result.CampaignId,
            result.CampaignIdentity?.Component ?? "(unspecified)",
            boundary,
            contractVersion);

    // ---------------------------------------------------------------- NC-12

    /// <summary>
    /// NC-12: incomparable campaigns must not be reported as an improvement.
    /// Comparability requires the SAME binding on every dimension that changes
    /// what a score means.
    /// </summary>
    public sealed record ComparabilityBinding(
        string SourceRevision,
        string Tool,
        string ToolVersion,
        string ConfigurationIdentity,
        string ProductionScope,
        string TestScope,
        string ExecutionEnvironment);

    public static ComparabilityBinding Of(NormalizedMutationResult result, string productionScope, string testScope, string env)
        => new(
            result.CampaignIdentity?.SourceRevision ?? string.Empty,
            result.Tool,
            result.ToolVersion,
            result.ConfigurationIdentity,
            productionScope,
            testScope,
            env);

    public sealed record ComparabilityAssessment(
        bool DirectlyComparable,
        IReadOnlyList<string> Differences)
    {
        public string Describe() => DirectlyComparable
            ? "directly comparable: all bound dimensions match"
            : "NOT comparable: " + string.Join("; ", Differences);
    }

    public static ComparabilityAssessment AssessComparability(ComparabilityBinding a, ComparabilityBinding b)
    {
        var diffs = new List<string>();
        Compare(nameof(a.SourceRevision), a.SourceRevision, b.SourceRevision);
        Compare(nameof(a.Tool), a.Tool, b.Tool);
        Compare(nameof(a.ToolVersion), a.ToolVersion, b.ToolVersion);
        Compare(nameof(a.ConfigurationIdentity), a.ConfigurationIdentity, b.ConfigurationIdentity);
        Compare(nameof(a.ProductionScope), a.ProductionScope, b.ProductionScope);
        Compare(nameof(a.TestScope), a.TestScope, b.TestScope);
        Compare(nameof(a.ExecutionEnvironment), a.ExecutionEnvironment, b.ExecutionEnvironment);

        return new ComparabilityAssessment(diffs.Count == 0, diffs);

        void Compare(string dimension, string x, string y)
        {
            if (!string.Equals(x, y, StringComparison.Ordinal))
                diffs.Add($"{dimension} differs ({x} vs {y})");
        }
    }

    /// <summary>
    /// NC-12 enforcement: a delta/improvement claim between two campaigns is
    /// permitted only when the assessment finds no bound-dimension difference.
    /// </summary>
    public static ControlDecision EnforceComparability(ComparabilityBinding baseline, ComparabilityBinding candidate)
    {
        var assessment = AssessComparability(baseline, candidate);

        if (assessment.DirectlyComparable)
            return ControlDecision.Pass("NC-12", "delta claim permitted: campaigns are directly comparable");

        return ControlDecision.Fail("NC-12",
            $"incomparable campaigns must not be reported as change: {assessment.Describe()}. " +
            "A change in mutation score is not distinguishable from a change in measurement scope.");
    }

    // ------------------------------------------------------- score integrity

    /// <summary>
    /// Independently recomputes every published ratio from the population, so no
    /// reported figure can originate from an unspecified quantity.
    /// </summary>
    public static IReadOnlyList<ControlDecision> VerifyScoreRecomputation(NormalizedMutationResult result)
    {
        var pop = result.Population;
        var decisions = new List<ControlDecision>();

        double Expected(double v) => Math.Round(v, 6);

        decisions.Add(Check("NC-02", "DKR",
            Expected(pop.DkrDenominator == 0 ? 0 : (double)pop.Killed / pop.DkrDenominator), Expected(result.Scores.Dkr)));

        decisions.Add(Check("NC-02", "raw kill ratio",
            Expected(pop.TotalGenerated == 0 ? 0 : (double)pop.Killed / pop.TotalGenerated), Expected(result.Scores.RawKillRatio)));

        decisions.Add(Check("NC-02", "detection rate",
            Expected(pop.Killed + pop.Survived + pop.NoCoverage == 0 ? 0 : (double)pop.Killed / (pop.Killed + pop.Survived + pop.NoCoverage)),
            Expected(result.Scores.DetectionRate)));

        decisions.Add(CheckInt("NC-02", "denominator", pop.DkrDenominator, result.Denominator));

        return decisions;

        static ControlDecision Check(string id, string metric, double expected, double actual)
        {
            return Math.Abs(expected - actual) < 1e-6
                ? ControlDecision.Pass(id, $"{metric} recomputes exactly ({actual})")
                : ControlDecision.Fail(id, $"{metric} is not recomputable from the population: expected {expected}, reported {actual}");
        }

        static ControlDecision CheckInt(string id, string metric, int expected, int actual)
        {
            return expected == actual
                ? ControlDecision.Pass(id, $"{metric} recomputes exactly ({actual})")
                : ControlDecision.Fail(id, $"{metric} is not recomputable from the population: expected {expected}, reported {actual}");
        }
    }
}

/// <summary>The outcome of mechanically enforcing one control.</summary>
public sealed record ControlDecision(string ControlId, bool Passed, string Detail)
{
    public static ControlDecision Pass(string id, string detail) => new(id, true, detail);
    public static ControlDecision Fail(string id, string detail) => new(id, false, detail);

    public override string ToString() => $"{(Passed ? "PASS" : "FAIL")} {ControlId}: {Detail}";
}

/// <summary>
/// A stable, case-insensitive numeric formatter used by evidence serialization.
/// </summary>
public static class EvidenceNumber
{
    public static string Format(double value) => value.ToString("0.000000", CultureInfo.InvariantCulture);
}