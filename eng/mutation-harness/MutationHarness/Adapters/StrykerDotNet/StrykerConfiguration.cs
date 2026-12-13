using System.Text.Json.Serialization;

namespace MutationHarness.Adapters.StrykerDotNet;

/// <summary>
/// Stryker.NET mutation testing configuration.
/// </summary>
public sealed class StrykerConfiguration
{
    /// <summary>
    /// Path to the project file (.csproj) to mutate.
    /// </summary>
    [JsonPropertyName("projectPath")]
    public string ProjectPath { get; set; } = string.Empty;

    /// <summary>
    /// Paths to test project files (.csproj).
    /// </summary>
    [JsonPropertyName("testProjects")]
    public List<string> TestProjects { get; set; } = new();

    /// <summary>
    /// Path to stryker-config.json file.
    /// </summary>
    [JsonPropertyName("configFilePath")]
    public string ConfigFilePath { get; set; } = string.Empty;

    /// <summary>
    /// Mutation level (standard, advanced, custom).
    /// </summary>
    [JsonPropertyName("mutationLevel")]
    public string MutationLevel { get; set; } = "standard";

    /// <summary>
    /// List of excluded mutation operators.
    /// </summary>
    [JsonPropertyName("excludedMutations")]
    public List<string> ExcludedMutations { get; set; } = new();

    /// <summary>
    /// Maximum concurrent test runners.
    /// </summary>
    [JsonPropertyName("maxConcurrentTestRunners")]
    public int MaxConcurrentTestRunners { get; set; } = 4;

    /// <summary>
    /// Per-test timeout in milliseconds.
    /// </summary>
    [JsonPropertyName("timeoutMs")]
    public int TimeoutMs { get; set; } = 60000;

    /// <summary>
    /// Reporters to use (json, html, markdown, progress, cleartext).
    /// </summary>
    [JsonPropertyName("reporters")]
    public List<string> Reporters { get; set; } = new() { "json", "html", "markdown", "progress", "cleartext" };

    /// <summary>
    /// Output directory for reports.
    /// </summary>
    [JsonPropertyName("outputDirectory")]
    public string OutputDirectory { get; set; } = "mutation-reports";

    /// <summary>
    /// Break on initial test failure.
    /// </summary>
    [JsonPropertyName("breakOnInitialTestFailure")]
    public bool BreakOnInitialTestFailure { get; set; } = true;

    /// <summary>
    /// Baseline mode for incremental runs.
    /// </summary>
    [JsonPropertyName("baseline")]
    public bool Baseline { get; set; } = false;

    /// <summary>
    /// Since commit for incremental runs.
    /// </summary>
    [JsonPropertyName("since")]
    public string? Since { get; set; }

    /// <summary>
    /// Diagnostics mode.
    /// </summary>
    [JsonPropertyName("diagnostics")]
    public bool Diagnostics { get; set; } = false;

    /// <summary>
    /// Log level (trace, debug, info, warn, error).
    /// </summary>
    [JsonPropertyName("logLevel")]
    public string LogLevel { get; set; } = "info";

    /// <summary>
    /// Working directory for execution.
    /// </summary>
    [JsonIgnore]
    public string WorkingDirectory { get; set; } = string.Empty;

    /// <summary>
    /// Validates the configuration.
    /// </summary>
    public ValidationResult Validate()
    {
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(ProjectPath))
            errors.Add("ProjectPath is required");

        if (!TestProjects.Any())
            errors.Add("At least one TestProject is required");

        if (string.IsNullOrWhiteSpace(ConfigFilePath))
            errors.Add("ConfigFilePath is required");

        if (MaxConcurrentTestRunners < 1 || MaxConcurrentTestRunners > 16)
            errors.Add("MaxConcurrentTestRunners must be between 1 and 16");

        if (TimeoutMs < 1000)
            errors.Add("TimeoutMs must be at least 1000");

        return errors.Count == 0
            ? ValidationResult.Valid()
            : ValidationResult.Invalid(errors.ToArray());
    }
}