using System.Text.Json.Serialization;

namespace MutationHarness.Adapters.CargoMutants;

/// <summary>
/// cargo-mutants mutation testing configuration.
/// </summary>
public sealed class CargoMutantsConfiguration
{
    /// <summary>
    /// Path to Cargo workspace root.
    /// </summary>
    [JsonPropertyName("workspaceRoot")]
    public string WorkspaceRoot { get; set; } = string.Empty;

    /// <summary>
    /// Specific crates to mutate (optional, defaults to all).
    /// </summary>
    [JsonPropertyName("crates")]
    public List<string> Crates { get; set; } = new();

    /// <summary>
    /// Crates to exclude from mutation (e.g., Verus-verified crates).
    /// </summary>
    [JsonPropertyName("excludeCrates")]
    public List<string> ExcludeCrates { get; set; } = new();

    /// <summary>
    /// Specific mutators to use (default: all).
    /// </summary>
    [JsonPropertyName("mutators")]
    public List<string> Mutators { get; set; } = new();

    /// <summary>
    /// Timeout for individual test runs (seconds).
    /// </summary>
    [JsonPropertyName("timeoutSeconds")]
    public int TimeoutSeconds { get; set; } = 60;

    /// <summary>
    /// Maximum number of parallel jobs.
    /// </summary>
    [JsonPropertyName("jobs")]
    public int Jobs { get; set; } = 4;

    /// <summary>
    /// Build target (optional).
    /// </summary>
    [JsonPropertyName("target")]
    public string? Target { get; set; }

    /// <summary>
    /// Additional cargo arguments.
    /// </summary>
    [JsonPropertyName("cargoArgs")]
    public List<string> CargoArgs { get; set; } = new();

    /// <summary>
    /// Output format (json, terminal, html).
    /// </summary>
    [JsonPropertyName("outputFormat")]
    public string OutputFormat { get; set; } = "json";

    /// <summary>
    /// Output file path (relative to crate root).
    /// </summary>
    [JsonPropertyName("outputFile")]
    public string OutputFile { get; set; } = "mutation-report.json";

    /// <summary>
    /// Baseline file for incremental runs.
    /// </summary>
    [JsonPropertyName("baselineFile")]
    public string? BaselineFile { get; set; }

    /// <summary>
    /// Maximum mutants per function (0 = unlimited).
    /// </summary>
    [JsonPropertyName("maxMutantsPerFunction")]
    public int MaxMutantsPerFunction { get; set; } = 0;

    /// <summary>
    /// Ignore ignored tests.
    /// </summary>
    [JsonPropertyName("ignoreIgnoredTests")]
    public bool IgnoreIgnoredTests { get; set; } = true;

    /// <summary>
    /// Run tests in release mode.
    /// </summary>
    [JsonPropertyName("release")]
    public bool Release { get; set; } = true;

    /// <summary>
    /// Validates the configuration.
    /// </summary>
    public ValidationResult Validate()
    {
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(WorkspaceRoot))
            errors.Add("WorkspaceRoot is required");

        if (!Directory.Exists(WorkspaceRoot))
            errors.Add($"WorkspaceRoot does not exist: {WorkspaceRoot}");

        if (!File.Exists(Path.Combine(WorkspaceRoot, "Cargo.toml")))
            errors.Add($"No Cargo.toml found in WorkspaceRoot: {WorkspaceRoot}");

        if (TimeoutSeconds < 1)
            errors.Add("TimeoutSeconds must be at least 1");

        if (Jobs < 1 || Jobs > 16)
            errors.Add("Jobs must be between 1 and 16");

        return errors.Count == 0
            ? ValidationResult.Valid()
            : ValidationResult.Invalid(errors.ToArray());
    }
}