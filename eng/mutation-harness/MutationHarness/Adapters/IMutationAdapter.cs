using System.Text.Json;

namespace MutationHarness.Adapters;

/// <summary>
/// Base interface for all mutation tool adapters.
/// </summary>
public interface IMutationAdapter
{
    /// <summary>
    /// Unique tool identifier (e.g., "Stryker.NET", "cargo-mutants", "Stryker-JS", "defective-variants").
    /// </summary>
    string ToolId { get; }

    /// <summary>
    /// Gets the tool version.
    /// </summary>
    Task<ToolVersion> GetVersionAsync(CancellationToken ct = default);

    /// <summary>
    /// Validates the adapter configuration before execution.
    /// </summary>
    Task<ValidationResult> ValidateConfigurationAsync(object config, CancellationToken ct = default);

    /// <summary>
    /// Executes a mutation campaign with the given configuration.
    /// </summary>
    Task<MutationResult> ExecuteAsync(object config, CancellationToken ct = default);

    /// <summary>
    /// Gets supported mutation operators for this tool.
    /// </summary>
    IEnumerable<string> GetSupportedOperators();
}

/// <summary>
/// Tool version information.
/// </summary>
public sealed class ToolVersion
{
    public string Tool { get; set; } = string.Empty;
    public string Version { get; set; } = string.Empty;
    public string? Commit { get; set; }
    public DateTimeOffset? ReleaseDate { get; set; }

    public override string ToString() => $"{Tool} {Version}";
}

/// <summary>
/// Base mutation result containing raw tool output and artifacts.
/// </summary>
public abstract class MutationResult
{
    public string Tool { get; set; } = string.Empty;
    public string ToolVersion { get; set; } = string.Empty;
    public string RawOutput { get; set; } = string.Empty;
    public string RawError { get; set; } = string.Empty;
    public int ExitCode { get; set; }
    public MutationArtifacts Artifacts { get; set; } = new();
    public EvidenceHashes EvidenceHashes { get; set; } = new();
    public JsonElement? RawJson { get; set; }
}

/// <summary>
/// Mutation campaign artifacts.
/// </summary>
public sealed class MutationArtifacts
{
    public string RawReportPath { get; set; } = string.Empty;
    public string HtmlReportPath { get; set; } = string.Empty;
    public string MarkdownReportPath { get; set; } = string.Empty;
    public string CheckpointPath { get; set; } = string.Empty;
    public string TestResultsPath { get; set; } = string.Empty;
    public string CoverageReportPath { get; set; } = string.Empty;
}

/// <summary>
/// Evidence hashes for integrity verification.
/// </summary>
public sealed class EvidenceHashes
{
    public string RawReportSha256 { get; set; } = string.Empty;
    public string TestResultsSha256 { get; set; } = string.Empty;
    public string CoverageReportSha256 { get; set; } = string.Empty;
    public string ManifestSha256 { get; set; } = string.Empty;
}

/// <summary>
/// Simple validation result.
/// </summary>
public sealed class ValidationResult
{
    public bool IsValid { get; }
    public IReadOnlyList<string> Errors { get; }

    public ValidationResult(bool isValid, IEnumerable<string>? errors = null)
    {
        IsValid = isValid;
        Errors = errors?.ToList().AsReadOnly() ?? new List<string>().AsReadOnly();
    }

    public static ValidationResult Valid() => new(true);
    public static ValidationResult Invalid(params string[] errors) => new(false, errors);
}