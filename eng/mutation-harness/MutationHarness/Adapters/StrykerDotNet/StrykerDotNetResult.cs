using System.Text.Json;
using MutationHarness.NativeQualification;

namespace MutationHarness.Adapters.StrykerDotNet;

/// <summary>
/// Stryker.NET mutation testing result.
/// </summary>
public sealed class StrykerDotNetResult : MutationResult
{
    /// <summary>
    /// Total mutants generated.
    /// </summary>
    public int TotalMutants { get; set; }

    /// <summary>
    /// Mutants killed by tests.
    /// </summary>
    public int Killed { get; set; }

    /// <summary>
    /// Mutants that survived (tests passed).
    /// </summary>
    public int Survived { get; set; }

    /// <summary>
    /// Mutants that timed out.
    /// </summary>
    public int Timeout { get; set; }

    /// <summary>
    /// Mutants with no test coverage.
    /// </summary>
    public int NoCoverage { get; set; }

    /// <summary>
    /// Mutants causing compilation failure.
    /// </summary>
    public int CompileError { get; set; }

    /// <summary>
    /// Mutants causing runtime errors.
    /// </summary>
    public int RuntimeError { get; set; }

    /// <summary>
    /// Explicitly excluded/ignored mutants.
    /// </summary>
    public int Excluded { get; set; }

    /// <summary>
    /// Cancelled mutants.
    /// </summary>
    public int Cancelled { get; set; }

    /// <summary>
    /// Stryker.NET mutation score percentage (Killed / TotalMutants * 100).
    /// </summary>
    public double MutationScore { get; set; }

    /// <summary>
    /// Parses Stryker.NET JSON report into result object.
    ///
    /// Population integrity rule (NATIVE-QUALIFICATION-01): the population is
    /// DERIVED FROM THE PER-MUTANT RECORDS in files[].mutants[].status, not
    /// from a summary block. The genuine Stryker.NET 4.2.0 report shape
    /// (schemaVersion/thresholds/projectRoot/files/testFiles) carries NO
    /// summary counts at all, so a summary-only reader silently normalizes a
    /// real 18-mutant campaign to a zero population. When a summary block IS
    /// present it is cross-checked and any disagreement is recorded in
    /// <see cref="MutationResult.RawError"/> rather than silently preferred.
    ///
    /// Structural and classification failures propagate (fail closed); only
    /// summary-block handling degrades into a recorded error.
    /// </summary>
    public static StrykerDotNetResult FromJsonReport(JsonElement json, string toolVersion)
    {
        // Outside the try/catch on purpose: an unrecognised report, an empty
        // population, a duplicate identity or an unmapped status must throw.
        var derived = MutationReportPopulation.Derive(json);

        var result = new StrykerDotNetResult
        {
            Tool = "Stryker.NET",
            ToolVersion = toolVersion
        };

        try
        {
            if (json.TryGetProperty("mutationScore", out var scoreProp))
                result.MutationScore = scoreProp.GetDouble();
            else if (derived.TotalGenerated > 0)
                result.MutationScore = Math.Round(100.0 * derived.Killed / derived.TotalGenerated, 2);

            result.TotalMutants = derived.TotalGenerated;
            result.Killed = derived.Killed;
            result.Survived = derived.Survived;
            result.Timeout = derived.TimedOut;
            result.NoCoverage = derived.NoCoverage;
            result.CompileError = derived.CompileError;
            result.RuntimeError = derived.RuntimeError;
            result.Excluded = derived.Excluded;
            result.Cancelled = derived.Cancelled;

            var discrepancies = new List<string>();
            foreach (var (key, native, derivedCount) in new[]
                     {
                         ("totalMutants", TryReadInt32(json, "totalMutants") ?? TryReadInt32(json, "total"), derived.TotalGenerated),
                         ("killed", TryReadInt32(json, "killed"), derived.Killed),
                         ("survived", TryReadInt32(json, "survived"), derived.Survived),
                         ("timeout", TryReadInt32(json, "timeout"), derived.TimedOut),
                         ("noCoverage", TryReadInt32(json, "noCoverage"), derived.NoCoverage),
                         ("compileError", TryReadInt32(json, "compileError"), derived.CompileError),
                         ("runtimeError", TryReadInt32(json, "runtimeError"), derived.RuntimeError),
                         ("ignored", TryReadInt32(json, "ignored") ?? TryReadInt32(json, "excluded"), derived.Excluded),
                     })
            {
                if (native.HasValue && native.Value != derivedCount)
                    discrepancies.Add($"summary '{key}'={native.Value} disagrees with per-mutant count={derivedCount}");
            }

            if (discrepancies.Count > 0)
                result.RawError = "Stryker.NET report summary disagrees with per-mutant records: " +
                                  string.Join("; ", discrepancies);
        }
        catch (Exception ex)
        {
            result.RawError = $"Failed to read Stryker.NET report summary: {ex.Message}";
        }

        return result;
    }

    private static int? TryReadInt32(JsonElement json, string name) =>
        json.TryGetProperty(name, out var prop) &&
        (prop.ValueKind == JsonValueKind.Number) &&
        prop.TryGetInt32(out var value)
            ? value
            : null;
}
