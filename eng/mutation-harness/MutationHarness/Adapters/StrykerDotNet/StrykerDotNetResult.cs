using System.Text.Json;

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
    /// </summary>
    public static StrykerDotNetResult FromJsonReport(JsonElement json, string toolVersion)
    {
        var result = new StrykerDotNetResult
        {
            Tool = "Stryker.NET",
            ToolVersion = toolVersion
        };

        try
        {
            // Stryker.NET JSON structure varies by version; handle common fields
            if (json.TryGetProperty("mutationScore", out var scoreProp))
                result.MutationScore = scoreProp.GetDouble();

            if (json.TryGetProperty("totalMutants", out var totalProp))
                result.TotalMutants = totalProp.GetInt32();
            else if (json.TryGetProperty("total", out totalProp))
                result.TotalMutants = totalProp.GetInt32();

            if (json.TryGetProperty("killed", out var killedProp))
                result.Killed = killedProp.GetInt32();

            if (json.TryGetProperty("survived", out var survivedProp))
                result.Survived = survivedProp.GetInt32();

            if (json.TryGetProperty("timeout", out var timeoutProp))
                result.Timeout = timeoutProp.GetInt32();

            if (json.TryGetProperty("noCoverage", out var noCoverageProp))
                result.NoCoverage = noCoverageProp.GetInt32();

            if (json.TryGetProperty("compileError", out var compileErrorProp))
                result.CompileError = compileErrorProp.GetInt32();

            if (json.TryGetProperty("runtimeError", out var runtimeErrorProp))
                result.RuntimeError = runtimeErrorProp.GetInt32();

            if (json.TryGetProperty("ignored", out var ignoredProp))
                result.Excluded = ignoredProp.GetInt32();
            else if (json.TryGetProperty("excluded", out ignoredProp))
                result.Excluded = ignoredProp.GetInt32();

            // Calculate cancelled if not present
            var accounted = result.Killed + result.Survived + result.Timeout +
                           result.NoCoverage + result.CompileError +
                           result.RuntimeError + result.Excluded;
            result.Cancelled = Math.Max(0, result.TotalMutants - accounted);
        }
        catch (Exception ex)
        {
            result.RawError = $"Failed to parse Stryker.NET JSON: {ex.Message}";
        }

        return result;
    }
}