using System.Text.Json.Serialization;

namespace MutationHarness.Adapters.StrykerJS;

/// <summary>
/// Stryker-JS mutation testing configuration for TypeScript/JavaScript.
/// </summary>
public sealed class StrykerJSConfiguration
{
    /// <summary>
    /// Project root directory.
    /// </summary>
    [JsonPropertyName("projectRoot")]
    public string ProjectRoot { get; set; } = string.Empty;

    /// <summary>
    /// Files to mutate (glob patterns).
    /// </summary>
    [JsonPropertyName("mutatePatterns")]
    public List<string> MutatePatterns { get; set; } = new() { "src/**/*.ts" };

    /// <summary>
    /// Files to exclude from mutation.
    /// </summary>
    [JsonPropertyName("excludePatterns")]
    public List<string> ExcludePatterns { get; set; } = new()
    {
        "src/**/*.test.ts",
        "src/**/*.spec.ts",
        "src/**/*.d.ts"
    };

    /// <summary>
    /// Test runner (vitest, jest, mocha, etc.).
    /// </summary>
    [JsonPropertyName("testRunner")]
    public string TestRunner { get; set; } = "vitest";

    /// <summary>
    /// Reporters to use.
    /// </summary>
    [JsonPropertyName("reporters")]
    public List<string> Reporters { get; set; } = new()
    {
        "html", "json", "markdown", "progress", "clear-text"
    };

    /// <summary>
    /// Coverage analysis mode (perTest, off, all).
    /// </summary>
    [JsonPropertyName("coverageAnalysis")]
    public string CoverageAnalysis { get; set; } = "perTest";

    /// <summary>
    /// Thresholds for mutation score.
    /// </summary>
    [JsonPropertyName("thresholds")]
    public Thresholds Thresholds { get; set; } = new()
    {
        High = 80,
        Low = 60,
        Break = 50
    };

    /// <summary>
    /// Mutator configuration.
    /// </summary>
    [JsonPropertyName("mutator")]
    public MutatorConfig Mutator { get; set; } = new()
    {
        ExcludedMutations = new List<string>()
    };

    /// <summary>
    /// Concurrency level.
    /// </summary>
    [JsonPropertyName("concurrency")]
    public int Concurrency { get; set; } = 4;

    /// <summary>
    /// Timeout in milliseconds.
    /// </summary>
    [JsonPropertyName("timeoutMs")]
    public int TimeoutMs { get; set; } = 60000;

    /// <summary>
    /// Max concurrent test runners.
    /// </summary>
    [JsonPropertyName("maxConcurrentTestRunners")]
    public int MaxConcurrentTestRunners { get; set; } = 4;

    /// <summary>
    /// Break on initial test failure.
    /// </summary>
    [JsonPropertyName("breakOnInitialTestFailure")]
    public bool BreakOnInitialTestFailure { get; set; } = true;

    /// <summary>
    /// Since commit for incremental runs.
    /// </summary>
    [JsonPropertyName("since")]
    public string? Since { get; set; }

    /// <summary>
    /// Log level.
    /// </summary>
    [JsonPropertyName("logLevel")]
    public string LogLevel { get; set; } = "info";

    /// <summary>
    /// Validates the configuration.
    /// </summary>
    public ValidationResult Validate()
    {
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(ProjectRoot))
            errors.Add("ProjectRoot is required");

        if (!Directory.Exists(ProjectRoot))
            errors.Add($"ProjectRoot does not exist: {ProjectRoot}");

        if (!MutatePatterns.Any())
            errors.Add("At least one mutate pattern is required");

        if (string.IsNullOrWhiteSpace(TestRunner))
            errors.Add("TestRunner is required");

        if (Concurrency < 1 || Concurrency > 16)
            errors.Add("Concurrency must be between 1 and 16");

        if (TimeoutMs < 1000)
            errors.Add("TimeoutMs must be at least 1000");

        return errors.Count == 0
            ? ValidationResult.Valid()
            : ValidationResult.Invalid(errors.ToArray());
    }
}

/// <summary>
/// Mutation score thresholds.
/// </summary>
public sealed class Thresholds
{
    [JsonPropertyName("high")]
    public int High { get; set; }

    [JsonPropertyName("low")]
    public int Low { get; set; }

    [JsonPropertyName("break")]
    public int Break { get; set; }
}

/// <summary>
/// Mutator configuration.
/// </summary>
public sealed class MutatorConfig
{
    [JsonPropertyName("excludedMutations")]
    public List<string> ExcludedMutations { get; set; } = new();
}