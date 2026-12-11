namespace MutationHarness.Normalizer;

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