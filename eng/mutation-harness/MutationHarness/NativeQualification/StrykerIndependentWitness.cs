using System.Text.Json;

namespace MutationHarness.NativeQualification;

/// <summary>
/// INDEPENDENT reconciliation witness for Stryker.NET native reports.
///
/// Per Phase B §4.3 this deliberately does NOT reuse the harness's production
/// normalizer. It parses the native report directly from raw JSON and
/// recomputes the population from the file/mutant tree. The production
/// normalizer and this witness are two independent readers of the same
/// artifact; agreement between them is evidence, and disagreement is a
/// detected defect rather than a silent pass.
///
/// Native status strings observed in Stryker.NET 4.2.0 reports:
///   Killed, Survived, Ignored, NoCoverage, CompileError, Timeout.
/// Unknown strings MUST fail closed.
/// </summary>
public static class StrykerIndependentWitness
{
    /// <summary>Canonical classification of a native Stryker.NET status.</summary>
    public static string Classify(string nativeStatus) => nativeStatus.Trim().ToLowerInvariant() switch
    {
        "killed" => "Killed",
        "survived" => "Survived",
        "ignored" => "Excluded",
        "nocoverage" => "NoCoverage",
        "compileerror" => "CompileError",
        "timeout" => "TimedOut",
        _ => throw new InvalidOperationException(
            $"unrecognized Stryker.NET mutant status '{nativeStatus}'; unsupported classifications must fail closed")
    };

    /// <summary>
    /// Parses a native report and returns the independently recomputed population.
    /// </summary>
    public static WitnessPopulation Reconcile(string reportPath)
    {
        if (!File.Exists(reportPath))
            throw new FileNotFoundException($"native report not found: {reportPath}", reportPath);

        using var document = JsonDocument.Parse(File.ReadAllText(reportPath));
        var root = document.RootElement;

        var files = root.TryGetProperty("files", out var filesEl) && filesEl.ValueKind == JsonValueKind.Object
            ? filesEl
            : throw new InvalidOperationException("native report has no 'files' object");

        var mutants = new List<WitnessMutant>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var file in files.EnumerateObject())
        {
            var filePath = file.Name;

            if (!file.Value.TryGetProperty("mutants", out var mutantsEl) ||
                mutantsEl.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            foreach (var mutant in mutantsEl.EnumerateArray())
            {
                var id = mutant.TryGetProperty("id", out var idEl) ? idEl.GetString() ?? string.Empty : string.Empty;
                var status = mutant.TryGetProperty("status", out var stEl) ? stEl.GetString() ?? string.Empty : string.Empty;
                var mutator = mutant.TryGetProperty("mutatorName", out var mnEl) ? mnEl.GetString() ?? string.Empty : string.Empty;
                var coveredBy = mutant.TryGetProperty("coveredBy", out var cbEl) && cbEl.ValueKind == JsonValueKind.Array
                    ? cbEl.EnumerateArray().Count(e => e.ValueKind == JsonValueKind.String)
                    : 0;

                var identity = $"{filePath}#{id}";
                if (string.IsNullOrEmpty(id))
                    throw new InvalidOperationException("native report contains a mutant with no identity");

                // Duplicate identity must fail closed: duplicates inflate a population.
                if (!seen.Add(identity))
                    throw new InvalidOperationException($"duplicate mutant identity in native report: {identity}");

                mutants.Add(new WitnessMutant
                {
                    Identity = identity,
                    FilePath = filePath,
                    Mutator = mutator,
                    NativeStatus = status,
                    Covered = coveredBy > 0
                });
            }
        }

        // Classify; an unrecognized status throws here rather than being dropped.
        foreach (var m in mutants)
        {
            m.CanonicalStatus = Classify(m.NativeStatus);
        }

        return new WitnessPopulation(mutants);
    }
}

/// <summary>One native mutant as read by the independent witness.</summary>
public sealed class WitnessMutant
{
    public string Identity { get; set; } = string.Empty;
    public string FilePath { get; set; } = string.Empty;
    public string Mutator { get; set; } = string.Empty;
    public string NativeStatus { get; set; } = string.Empty;
    public bool Covered { get; set; }
    public string CanonicalStatus { get; set; } = string.Empty;
}

/// <summary>Independently recomputed population.</summary>
public sealed class WitnessPopulation
{
    public IReadOnlyList<WitnessMutant> Mutants { get; }

    public int Total => Mutants.Count;
    public int Killed => CountOf("Killed");
    public int Survived => CountOf("Survived");
    public int Excluded => CountOf("Excluded");
    public int NoCoverage => CountOf("NoCoverage");
    public int CompileError => CountOf("CompileError");
    public int TimedOut => CountOf("TimedOut");

    /// <summary>
    /// Canonical DKR denominator per PENGHOU-MUTATION-CONTRACT-2026-R1:
    /// Killed + Survived. Excluded, NoCoverage, CompileError and TimedOut are
    /// excluded from the denominator but must remain visible.
    /// </summary>
    public int DkrDenominator => Killed + Survived;

    /// <summary>DKR computed by the witness alone.</summary>
    public double Dkr => DkrDenominator == 0 ? 0 : (double)Killed / DkrDenominator;

    public WitnessPopulation(IReadOnlyList<WitnessMutant> mutants) => Mutants = mutants;

    private int CountOf(string canonicalStatus) =>
        Mutants.Count(m => string.Equals(m.CanonicalStatus, canonicalStatus, StringComparison.Ordinal));
}