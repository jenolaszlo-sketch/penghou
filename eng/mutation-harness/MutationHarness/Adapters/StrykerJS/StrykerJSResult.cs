using System.Text.Json;
using MutationHarness.NativeQualification;

namespace MutationHarness.Adapters.StrykerJS;

/// <summary>
/// Stryker-JS mutation testing result.
/// </summary>
public sealed class StrykerJSResult : MutationResult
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
    public int TimedOut { get; set; }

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
    /// Explicitly ignored/excluded mutants.
    /// </summary>
    public int Ignored { get; set; }

    /// <summary>
    /// Stryker-JS mutation score percentage.
    /// </summary>
    public double MutationScore { get; set; }

    /// <summary>
    /// Parses StrykerJS JSON report into result object.
    ///
    /// Same population integrity rule as Stryker.NET: the genuine StrykerJS
    /// 10.x report is the standard mutation-testing report schema
    /// (files -> mutants[] with a per-mutant status) and carries NO summary
    /// counts, so the population is derived from the per-mutant records. A
    /// summary-only reader would silently normalize a real 20-mutant campaign
    /// to a zero population. Cross-checking and fail-closed behaviour are
    /// shared with the Stryker.NET parser.
    /// </summary>
    public static StrykerJSResult FromJsonReport(JsonElement json, string toolVersion)
    {
        var derived = MutationReportPopulation.Derive(json);

        var result = new StrykerJSResult
        {
            Tool = "StrykerJS",
            ToolVersion = toolVersion
        };

        result.TotalMutants = derived.TotalGenerated;
        result.Killed = derived.Killed;
        result.Survived = derived.Survived;
        result.TimedOut = derived.TimedOut;
        result.NoCoverage = derived.NoCoverage;
        result.CompileError = derived.CompileError;
        result.RuntimeError = derived.RuntimeError;
        result.Ignored = derived.Excluded;

        // StrykerJS reports the mutation score as Killed / TotalMutants.
        result.MutationScore = Math.Round(100.0 * derived.Killed / derived.TotalGenerated, 2);

        if (string.IsNullOrWhiteSpace(toolVersion) || toolVersion == "unknown")
        {
            result.RawError =
                "StrykerJS version was not independently measured; the tool identity is unresolved";
        }

        return result;
    }
}