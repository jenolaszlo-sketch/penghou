using System.Text.Json;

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
    /// Parses Stryker-JS JSON report into result object.
    /// </summary>
    public static StrykerJSResult FromJsonReport(JsonElement json, string toolVersion)
    {
        var result = new StrykerJSResult
        {
            Tool = "Stryker-JS",
            ToolVersion = toolVersion
        };

        try
        {
            // Stryker-JS JSON structure
            if (json.TryGetProperty("mutationScore", out var scoreProp))
                result.MutationScore = scoreProp.GetDouble();

            // Stryker-JS may have results in different structures
            if (json.TryGetProperty("results", out var resultsProp) && resultsProp.ValueKind == JsonValueKind.Object)
            {
                if (resultsProp.TryGetProperty("totalMutants", out var totalProp))
                    result.TotalMutants = totalProp.GetInt32();
                if (resultsProp.TryGetProperty("killed", out var killedProp))
                    result.Killed = killedProp.GetInt32();
                if (resultsProp.TryGetProperty("survived", out var survivedProp))
                    result.Survived = survivedProp.GetInt32();
                if (resultsProp.TryGetProperty("timedOut", out var timedOutProp))
                    result.TimedOut = timedOutProp.GetInt32();
                if (resultsProp.TryGetProperty("noCoverage", out var noCoverageProp))
                    result.NoCoverage = noCoverageProp.GetInt32();
                if (resultsProp.TryGetProperty("compileError", out var compileErrorProp))
                    result.CompileError = compileErrorProp.GetInt32();
                if (resultsProp.TryGetProperty("runtimeError", out var runtimeErrorProp))
                    result.RuntimeError = runtimeErrorProp.GetInt32();
                if (resultsProp.TryGetProperty("ignored", out var ignoredProp))
                    result.Ignored = ignoredProp.GetInt32();
            }
            else
            {
                // Fallback to top-level properties
                if (json.TryGetProperty("totalMutants", out var totalProp))
                    result.TotalMutants = totalProp.GetInt32();
                if (json.TryGetProperty("killed", out var killedProp))
                    result.Killed = killedProp.GetInt32();
                if (json.TryGetProperty("survived", out var survivedProp))
                    result.Survived = survivedProp.GetInt32();
                if (json.TryGetProperty("timedOut", out var timedOutProp))
                    result.TimedOut = timedOutProp.GetInt32();
                if (json.TryGetProperty("noCoverage", out var noCoverageProp))
                    result.NoCoverage = noCoverageProp.GetInt32();
                if (json.TryGetProperty("compileError", out var compileErrorProp))
                    result.CompileError = compileErrorProp.GetInt32();
                if (json.TryGetProperty("runtimeError", out var runtimeErrorProp))
                    result.RuntimeError = runtimeErrorProp.GetInt32();
                if (json.TryGetProperty("ignored", out var ignoredProp))
                    result.Ignored = ignoredProp.GetInt32();
            }
        }
        catch (Exception ex)
        {
            result.RawError = $"Failed to parse Stryker-JS JSON: {ex.Message}";
        }

        return result;
    }
}