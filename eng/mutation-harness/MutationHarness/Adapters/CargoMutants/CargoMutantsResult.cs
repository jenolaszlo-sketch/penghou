using System.Text.Json;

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
    public static CargoMutantsResult FromJsonReport(JsonElement json, string toolVersion)
    {
        var result = new CargoMutantsResult
        {
            Tool = "cargo-mutants",
            ToolVersion = toolVersion
        };

        try
        {
            // cargo-mutants JSON structure
            if (json.TryGetProperty("mutation_score", out var scoreProp))
                result.MutationScore = scoreProp.GetDouble() * 100; // Convert to percentage

            if (json.TryGetProperty("total_mutants", out var totalProp))
                result.TotalMutants = totalProp.GetInt32();

            if (json.TryGetProperty("killed", out var killedProp))
                result.Killed = killedProp.GetInt32();

            if (json.TryGetProperty("survived", out var survivedProp))
                result.Survived = survivedProp.GetInt32();

            if (json.TryGetProperty("timeout", out var timeoutProp))
                result.Timeout = timeoutProp.GetInt32();

            if (json.TryGetProperty("no_coverage", out var noCoverageProp))
                result.NoCoverage = noCoverageProp.GetInt32();

            if (json.TryGetProperty("build_failure", out var buildFailureProp))
                result.BuildFailure = buildFailureProp.GetInt32();

            if (json.TryGetProperty("test_error", out var testErrorProp))
                result.TestError = testErrorProp.GetInt32();

            if (json.TryGetProperty("skipped", out var skippedProp))
                result.Skipped = skippedProp.GetInt32();
        }
        catch (Exception ex)
        {
            result.RawError = $"Failed to parse cargo-mutants JSON: {ex.Message}";
        }

        return result;
    }
}