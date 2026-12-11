using System.Diagnostics;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using MutationHarness.Config;

namespace MutationHarness.Checkpoint;

/// <summary>
/// Manages campaign checkpoints for resume capability.
/// Per Amendment 02 Section 10: shard-level checkpoints with validation.
/// </summary>
public sealed class CheckpointManager
{
    private readonly ILogger _logger;

    public CheckpointManager(ILogger? logger = null)
    {
        _logger = logger ?? NullLogger.Instance;
    }

    /// <summary>
    /// Creates a checkpoint from current campaign state.
    /// </summary>
    public async Task<Checkpoint> CreateCheckpointAsync(
        CampaignConfiguration config,
        CampaignState state,
        PartialResults? partialResults = null,
        CancellationToken ct = default)
    {
        var checkpoint = new Checkpoint
        {
            CampaignId = config.CampaignId,
            ProjectId = config.ProjectId,
            ConfigurationHash = config.ComputeConfigHash(),
            SourceRevision = await GetCurrentCommitAsync(config.RepositoryRoot, ct),
            Tool = config.MutationTool.ToString(),
            ToolVersion = config.ToolVersion,
            State = state,
            PartialResults = partialResults
        };

        checkpoint.CheckpointHash = checkpoint.ComputeHash();

        var checkpointPath = GetCheckpointPath(config);
        await WriteCheckpointAsync(checkpoint, checkpointPath, ct);

        _logger.LogInformation("Created checkpoint for campaign {CampaignId} at shard {Shard}/{Total}",
            config.CampaignId, state.CurrentShard, state.TotalShards);

        return checkpoint;
    }

    /// <summary>
    /// Validates a checkpoint file.
    /// </summary>
    public async Task<bool> ValidateCheckpointAsync(string checkpointPath, CancellationToken ct = default)
    {
        try
        {
            if (!File.Exists(checkpointPath))
            {
                _logger.LogWarning("Checkpoint file not found: {Path}", checkpointPath);
                return false;
            }

            var json = await File.ReadAllTextAsync(checkpointPath, ct);
            var checkpoint = JsonSerializer.Deserialize<Checkpoint>(json, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            if (checkpoint == null)
            {
                _logger.LogWarning("Failed to deserialize checkpoint: {Path}", checkpointPath);
                return false;
            }

            if (!checkpoint.ValidateIntegrity())
            {
                _logger.LogWarning("Checkpoint integrity check failed: {Path}", checkpointPath);
                return false;
            }

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to validate checkpoint: {Path}", checkpointPath);
            return false;
        }
    }

    /// <summary>
    /// Loads a checkpoint from file.
    /// </summary>
    public async Task<Checkpoint?> LoadCheckpointAsync(string checkpointPath, CancellationToken ct = default)
    {
        try
        {
            if (!File.Exists(checkpointPath))
                return null;

            var json = await File.ReadAllTextAsync(checkpointPath, ct);
            var checkpoint = JsonSerializer.Deserialize<Checkpoint>(json, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            if (checkpoint == null)
                return null;

            if (!checkpoint.ValidateIntegrity())
            {
                _logger.LogWarning("Checkpoint integrity check failed on load: {Path}", checkpointPath);
                return null;
            }

            return checkpoint;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load checkpoint: {Path}", checkpointPath);
            return null;
        }
    }

    /// <summary>
    /// Validates if a checkpoint is compatible for resume.
    /// Per Amendment 02 Section 10: incompatible resume conditions detected and rejected.
    /// </summary>
    public async Task<ResumeValidationResult> ValidateResumeCompatibilityAsync(
        Checkpoint checkpoint,
        CampaignConfiguration currentConfig,
        CancellationToken ct = default)
    {
        var errors = new List<string>();
        var warnings = new List<string>();

        var currentHash = currentConfig.ComputeConfigHash();
        if (checkpoint.ConfigurationHash != currentHash)
        {
            errors.Add($"Configuration mismatch: checkpoint={checkpoint.ConfigurationHash}, current={currentHash}");
        }

        var currentRevision = await GetCurrentCommitAsync(currentConfig.RepositoryRoot, ct);
        if (checkpoint.SourceRevision != currentRevision)
        {
            warnings.Add($"Source revision changed: checkpoint={checkpoint.SourceRevision}, current={currentRevision}");
        }

        if (checkpoint.Tool != currentConfig.MutationTool.ToString())
        {
            errors.Add($"Tool mismatch: checkpoint={checkpoint.Tool}, current={currentConfig.MutationTool}");
        }

        if (checkpoint.ToolVersion != currentConfig.ToolVersion)
        {
            warnings.Add($"Tool version changed: checkpoint={checkpoint.ToolVersion}, current={currentConfig.ToolVersion}");
        }

        if (checkpoint.CampaignId != currentConfig.CampaignId)
        {
            errors.Add($"Campaign ID mismatch: checkpoint={checkpoint.CampaignId}, current={currentConfig.CampaignId}");
        }

        return new ResumeValidationResult
        {
            CanResume = errors.Count == 0,
            Errors = errors,
            Warnings = warnings
        };
    }

    /// <summary>
    /// Gets the checkpoint file path for a campaign.
    /// </summary>
    public string GetCheckpointPath(CampaignConfiguration config)
    {
        var evidenceDir = Path.Combine(config.RepositoryRoot, "mutation-evidence", config.CampaignId);
        Directory.CreateDirectory(evidenceDir);
        return Path.Combine(evidenceDir, "checkpoint.json");
    }

    /// <summary>
    /// Writes checkpoint to file.
    /// </summary>
    private async Task WriteCheckpointAsync(Checkpoint checkpoint, string path, CancellationToken ct)
    {
        var json = JsonSerializer.Serialize(checkpoint, new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        });

        await File.WriteAllTextAsync(path, json, ct);
    }

    /// <summary>
    /// Gets current git commit SHA.
    /// </summary>
    private async Task<string> GetCurrentCommitAsync(string repositoryRoot, CancellationToken ct)
    {
        try
        {
            var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = "git",
                    Arguments = "rev-parse HEAD",
                    WorkingDirectory = repositoryRoot,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                }
            };

            process.Start();
            var output = await process.StandardOutput.ReadToEndAsync(ct);
            await process.WaitForExitAsync(ct);

            if (process.ExitCode == 0)
                return output.Trim();
        }
        catch
        {
        }

        return "unknown";
    }

    private sealed class NullLogger : ILogger<CheckpointManager>
    {
        public static readonly NullLogger Instance = new();
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => false;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) { }
    }
}

/// <summary>
/// Result of resume compatibility validation.
/// </summary>
public sealed class ResumeValidationResult
{
    public bool CanResume { get; set; }
    public List<string> Errors { get; set; } = new();
    public List<string> Warnings { get; set; } = new();
}