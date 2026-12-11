using System.Text.Json;
using Microsoft.Extensions.Logging;
using MutationHarness.Normalizer;

namespace MutationHarness.Store;

/// <summary>
/// Stores and manages mutation campaign evidence with integrity verification.
/// Per Amendment 02: evidence hashing, manifest generation, tamper detection.
/// </summary>
public sealed class EvidenceStore
{
    private readonly ILogger _logger;

    public EvidenceStore(ILogger? logger = null)
    {
        _logger = logger ?? NullLogger.Instance;
    }

    /// <summary>
    /// Stores all campaign evidence artifacts.
    /// </summary>
    public async Task<EvidenceManifest> StoreAsync(
        string campaignId,
        string projectId,
        NormalizedMutationResult result,
        string repositoryRoot,
        CancellationToken ct = default)
    {
        var evidenceDir = Path.Combine(repositoryRoot, "mutation-evidence", campaignId);
        Directory.CreateDirectory(evidenceDir);

        var artifacts = new List<EvidenceArtifact>();

        if (!string.IsNullOrWhiteSpace(result.Artifacts.RawReportPath) && File.Exists(result.Artifacts.RawReportPath))
        {
            var destPath = Path.Combine(evidenceDir, "mutation-report.json");
            File.Copy(result.Artifacts.RawReportPath, destPath, true);
            artifacts.Add(await CreateArtifactAsync(destPath, "mutation-report", ct));
        }

        if (!string.IsNullOrWhiteSpace(result.Artifacts.HtmlReportPath) && File.Exists(result.Artifacts.HtmlReportPath))
        {
            var destPath = Path.Combine(evidenceDir, "mutation-report.html");
            File.Copy(result.Artifacts.HtmlReportPath, destPath, true);
            artifacts.Add(await CreateArtifactAsync(destPath, "html-report", ct));
        }

        if (!string.IsNullOrWhiteSpace(result.Artifacts.MarkdownReportPath) && File.Exists(result.Artifacts.MarkdownReportPath))
        {
            var destPath = Path.Combine(evidenceDir, "mutation-report.md");
            File.Copy(result.Artifacts.MarkdownReportPath, destPath, true);
            artifacts.Add(await CreateArtifactAsync(destPath, "markdown-report", ct));
        }

        if (!string.IsNullOrWhiteSpace(result.Artifacts.TestResultsPath) && File.Exists(result.Artifacts.TestResultsPath))
        {
            var destPath = Path.Combine(evidenceDir, "test-results.trx");
            File.Copy(result.Artifacts.TestResultsPath, destPath, true);
            artifacts.Add(await CreateArtifactAsync(destPath, "test-results", ct));
        }

        if (!string.IsNullOrWhiteSpace(result.Artifacts.CoverageReportPath) && File.Exists(result.Artifacts.CoverageReportPath))
        {
            var destPath = Path.Combine(evidenceDir, "coverage.cobertura.xml");
            File.Copy(result.Artifacts.CoverageReportPath, destPath, true);
            artifacts.Add(await CreateArtifactAsync(destPath, "coverage", ct));
        }

        if (!string.IsNullOrWhiteSpace(result.Artifacts.CheckpointPath) && File.Exists(result.Artifacts.CheckpointPath))
        {
            var destPath = Path.Combine(evidenceDir, "checkpoint.json");
            File.Copy(result.Artifacts.CheckpointPath, destPath, true);
            artifacts.Add(await CreateArtifactAsync(destPath, "checkpoint", ct));
        }

        var normalizedPath = Path.Combine(evidenceDir, "normalized-result.json");
        var normalizedJson = JsonSerializer.Serialize(result, new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        });
        await File.WriteAllTextAsync(normalizedPath, normalizedJson, ct);
        artifacts.Add(await CreateArtifactAsync(normalizedPath, "normalized-result", ct));

        var manifest = new EvidenceManifest
        {
            CampaignId = campaignId,
            ProjectId = projectId,
            Timestamp = DateTimeOffset.UtcNow,
            Artifacts = artifacts,
            RepositoryRoot = repositoryRoot
        };

        manifest.ManifestSha256 = manifest.ComputeManifestHash();

        var manifestPath = Path.Combine(evidenceDir, "evidence-manifest.json");
        var manifestJson = JsonSerializer.Serialize(manifest, new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        });
        await File.WriteAllTextAsync(manifestPath, manifestJson, ct);

        _logger.LogInformation("Stored evidence for campaign {CampaignId}: {Count} artifacts", campaignId, artifacts.Count);

        return manifest;
    }

    /// <summary>
    /// Verifies evidence manifest integrity.
    /// </summary>
    public async Task<bool> VerifyManifestAsync(string manifestPath, CancellationToken ct = default)
    {
        try
        {
            if (!File.Exists(manifestPath))
            {
                _logger.LogWarning("Manifest file not found: {Path}", manifestPath);
                return false;
            }

            var json = await File.ReadAllTextAsync(manifestPath, ct);
            var manifest = JsonSerializer.Deserialize<EvidenceManifest>(json, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            if (manifest == null)
            {
                _logger.LogWarning("Failed to deserialize manifest: {Path}", manifestPath);
                return false;
            }

            var computedHash = manifest.ComputeManifestHash();
            if (computedHash != manifest.ManifestSha256)
            {
                _logger.LogWarning("Manifest hash mismatch: computed={Computed}, stored={Stored}", computedHash, manifest.ManifestSha256);
                return false;
            }

            foreach (var artifact in manifest.Artifacts)
            {
                if (!File.Exists(artifact.Path))
                {
                    _logger.LogWarning("Artifact missing: {Path}", artifact.Path);
                    return false;
                }

                var artifactHash = await ComputeFileHashAsync(artifact.Path, ct);
                if (artifactHash != artifact.Sha256)
                {
                    _logger.LogWarning("Artifact hash mismatch: {Path} (computed={Computed}, stored={Stored})", artifact.Path, artifactHash, artifact.Sha256);
                    return false;
                }
            }

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to verify manifest: {Path}", manifestPath);
            return false;
        }
    }

    /// <summary>
    /// Retrieves evidence artifacts for a campaign.
    /// </summary>
    public async Task<EvidenceManifest?> RetrieveAsync(string campaignId, string repositoryRoot, CancellationToken ct = default)
    {
        var manifestPath = Path.Combine(repositoryRoot, "mutation-evidence", campaignId, "evidence-manifest.json");

        if (!File.Exists(manifestPath))
            return null;

        var json = await File.ReadAllTextAsync(manifestPath, ct);
        return JsonSerializer.Deserialize<EvidenceManifest>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        });
    }

    private async Task<EvidenceArtifact> CreateArtifactAsync(string path, string type, CancellationToken ct)
    {
        var hash = await ComputeFileHashAsync(path, ct);
        return new EvidenceArtifact
        {
            Path = path,
            Sha256 = hash,
            Type = type,
            SizeBytes = new FileInfo(path).Length
        };
    }

    private async Task<string> ComputeFileHashAsync(string path, CancellationToken ct)
    {
        using var stream = File.OpenRead(path);
        using var sha256 = System.Security.Cryptography.SHA256.Create();
        var hash = await sha256.ComputeHashAsync(stream, ct);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private sealed class NullLogger : ILogger<EvidenceStore>
    {
        public static readonly NullLogger Instance = new();
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => false;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) { }
    }
}

/// <summary>
/// Evidence manifest with integrity hashes.
/// </summary>
public sealed class EvidenceManifest
{
    public string CampaignId { get; set; } = string.Empty;
    public string ProjectId { get; set; } = string.Empty;
    public DateTimeOffset Timestamp { get; set; } = DateTimeOffset.UtcNow;
    public List<EvidenceArtifact> Artifacts { get; set; } = new();
    public string RepositoryRoot { get; set; } = string.Empty;
    public string ManifestSha256 { get; set; } = string.Empty;

    /// <summary>
    /// Computes SHA-256 hash of the manifest (excluding the manifest hash itself).
    /// </summary>
    public string ComputeManifestHash()
    {
        var content = new
        {
            CampaignId,
            ProjectId,
            Timestamp,
            Artifacts = Artifacts.Select(a => new { a.Path, a.Sha256, a.Type, a.SizeBytes }),
            RepositoryRoot
        };

        var json = JsonSerializer.Serialize(content, new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        });

        using var sha256 = System.Security.Cryptography.SHA256.Create();
        var hash = sha256.ComputeHash(System.Text.Encoding.UTF8.GetBytes(json));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}

/// <summary>
/// Individual evidence artifact.
/// </summary>
public sealed class EvidenceArtifact
{
    public string Path { get; set; } = string.Empty;
    public string Sha256 { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
}