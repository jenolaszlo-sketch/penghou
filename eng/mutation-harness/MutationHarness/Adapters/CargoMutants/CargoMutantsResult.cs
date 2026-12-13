using System.Text.Json;
using System;

namespace MutationHarness.Adapters.CargoMutants;

/// <summary>
/// cargo-mutants mutation testing result.
/// </summary>
public sealed class CargoMutantsResult : MutationResult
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
    /// Mutants causing build failure.
    /// </summary>
    public int BuildFailure { get; set; }

    /// <summary>
    /// Mutants causing test errors (infrastructure).
    /// </summary>
    public int TestError { get; set; }

    /// <summary>
    /// Skipped/excluded mutants.
    /// </summary>
    public int Skipped { get; set; }

    /// <summary>
    /// cargo-mutants mutation score percentage.
    /// </summary>
    public double MutationScore { get; set; }

    /// <summary>
    /// Parses cargo-mutants JSON report into result object.
    /// </summary>
    /// <summary>
    /// Parses a cargo-mutants outcomes.json report into a result object.
    ///
    /// Population integrity rule (NATIVE-QUALIFICATION-01, same as the Stryker
    /// parsers): the population is DERIVED FROM THE PER-MUTANT OUTCOMES, not from
    /// root summary keys. A previous revision read root `killed`/`survived`,
    /// which do not exist in a genuine cargo-mutants report (it reports
    /// `caught`/`missed`), so a real 22-mutant campaign normalized to a zero
    /// population. Unmapped summaries fail closed rather than being absorbed.
    ///
    /// cargo-mutants has no coverage concept, so NoCoverage is always 0 and is
    /// never inferred; an unviable mutant maps to BuildFailure, and a test error
    /// maps to TestError.
    /// </summary>
    public static CargoMutantsResult FromJsonReport(JsonElement json, string toolVersion)
    {
        if (json.ValueKind != JsonValueKind.Object ||
            !json.TryGetProperty("outcomes", out var outcomesEl) ||
            outcomesEl.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidOperationException(
                "cargo-mutants report has no 'outcomes' array; a population cannot be derived from it");
        }

        var result = new CargoMutantsResult
        {
            Tool = "cargo-mutants",
            ToolVersion = toolVersion
        };

        foreach (var outcome in outcomesEl.EnumerateArray())
        {
            if (outcome.ValueKind != JsonValueKind.Object)
                throw new InvalidOperationException("cargo-mutants outcomes contains a non-object entry");

            if (!outcome.TryGetProperty("summary", out var summaryEl) ||
                summaryEl.ValueKind != JsonValueKind.String)
            {
                throw new InvalidOperationException(
                    "cargo-mutants outcome has no string summary; an outcome without a status cannot be classified");
            }

            var summary = summaryEl.GetString() ?? string.Empty;

            // The unmutated control run is identified structurally, not by its
            // summary text: cargo-mutants emits scenario:"Baseline" WITH
            // summary:"Success".
            var isMutantResult = outcome.TryGetProperty("scenario", out var scenario) &&
                                 scenario.ValueKind == JsonValueKind.Object &&
                                 scenario.TryGetProperty("Mutant", out _);

            if (!isMutantResult)
            {
                if (scenario.ValueKind == JsonValueKind.String &&
                    (summary == "Success" || summary == "Baseline"))
                {
                    continue;
                }

                throw new InvalidOperationException(
                    $"cargo-mutants outcome is neither a mutant result nor the control run " +
                    $"(summary '{summary}')");
            }

            switch (summary)
            {
                case "CaughtMutant": result.Killed++; break;
                case "MissedMutant": result.Survived++; break;
                case "Timeout": result.Timeout++; break;
                case "Unviable": result.BuildFailure++; break;
                default:
                    throw new InvalidOperationException(
                        $"unrecognized cargo-mutants outcome summary '{summary}'; " +
                        "unsupported classifications must fail closed");
            }

            result.TotalMutants++;
        }

        if (result.TotalMutants == 0)
        {
            throw new InvalidOperationException(
                "cargo-mutants report contains no mutant outcomes; an empty population cannot be reported");
        }

        result.MutationScore = Math.Round(100.0 * result.Killed / result.TotalMutants, 2);

        // Cross-check against the engine's own reported totals.
        foreach (var (key, derived) in new[]
                 {
                     ("total_mutants", result.TotalMutants),
                     ("caught", result.Killed),
                     ("missed", result.Survived),
                     ("timeout", result.Timeout),
                     ("unviable", result.BuildFailure),
                 })
        {
            if (json.TryGetProperty(key, out var reported) &&
                reported.ValueKind == JsonValueKind.Number &&
                reported.TryGetInt32(out var value) &&
                value != derived)
            {
                result.RawError = $"cargo-mutants report summary '{key}'={value} disagrees with the " +
                                  $"per-outcome count={derived}";
                break;
            }
        }

        return result;
    }
}