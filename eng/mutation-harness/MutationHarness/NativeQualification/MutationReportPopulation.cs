using System.Text.Json;

namespace MutationHarness.NativeQualification;

/// <summary>
/// Population derived from the per-mutant records of a native mutation report.
///
/// The Stryker family (Stryker.NET and StrykerJS) emits the standard
/// mutation-testing report schema: root.files → { language, source, mutants[] }
/// with a per-mutant status string. Neither engine emits summary counts in
/// that shape, so the population MUST be read from the per-mutant records.
///
/// This is the PRODUCTION reader. The independent witness
/// (<see cref="StrykerIndependentWitness"/>) deliberately re-implements the same
/// reading separately, so that agreement between the two is evidence rather
/// than a tautology.
/// </summary>
public static class MutationReportPopulation
{
    /// <summary>
    /// Derives the population from per-mutant records.
    ///
    /// Fails closed on: a missing files object, an empty population, a duplicate
    /// mutant identity, or a status that is not one of the standard mutation
    /// statuses. Nothing is ever absorbed into Cancelled, because that would
    /// manufacture a count.
    /// </summary>
    public static DerivedPopulation Derive(JsonElement root)
    {
        if (!root.TryGetProperty("files", out var filesEl) ||
            filesEl.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidOperationException(
                "mutation report has no 'files' object; a population cannot be derived from it");
        }

        var population = new DerivedPopulation();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var file in filesEl.EnumerateObject())
        {
            if (!file.Value.TryGetProperty("mutants", out var mutantsEl) ||
                mutantsEl.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            foreach (var mutant in mutantsEl.EnumerateArray())
            {
                var id = mutant.TryGetProperty("id", out var idEl)
                    ? idEl.GetString() ?? string.Empty
                    : string.Empty;
                var identity = $"{file.Name}|{id}";

                if (!seen.Add(identity))
                {
                    throw new InvalidOperationException(
                        $"duplicate mutant identity '{identity}' in mutation report; a duplicated " +
                        "population member cannot be counted twice");
                }

                var status = mutant.TryGetProperty("status", out var stEl)
                    ? stEl.GetString() ?? string.Empty
                    : string.Empty;

                switch (status.Trim().ToLowerInvariant())
                {
                    case "killed": population.Killed++; break;
                    case "survived": population.Survived++; break;
                    case "ignored": population.Excluded++; break;
                    case "nocoverage": population.NoCoverage++; break;
                    case "compileerror": population.CompileError++; break;
                    case "timeout": population.TimedOut++; break;
                    case "runtimeerror": population.RuntimeError++; break;
                    default:
                        throw new InvalidOperationException(
                            $"unrecognized mutant status '{status}' for mutant '{identity}'; " +
                            "unsupported classifications must fail closed");
                }

                population.TotalGenerated++;
            }
        }

        if (population.TotalGenerated == 0)
        {
            throw new InvalidOperationException(
                "mutation report contains no mutants; an empty population cannot be reported as a campaign");
        }

        return population;
    }
}

/// <summary>Population counts derived from per-mutant records.</summary>
public sealed class DerivedPopulation
{
    public int TotalGenerated { get; set; }
    public int Killed { get; set; }
    public int Survived { get; set; }
    public int TimedOut { get; set; }
    public int NoCoverage { get; set; }
    public int CompileError { get; set; }
    public int RuntimeError { get; set; }
    public int Excluded { get; set; }
    public int Cancelled { get; set; }
}