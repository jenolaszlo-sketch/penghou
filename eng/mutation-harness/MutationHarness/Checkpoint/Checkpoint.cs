using System.Text.Json;
using System.Text.Json.Serialization;

namespace MutationHarness.Checkpoint;

/// <summary>
/// Campaign checkpoint for resume capability.
/// Per Amendment 02 Section 10: checkpoint at shard/campaign boundaries.
/// </summary>
public sealed class Checkpoint
{
    /// <summary>
    /// Campaign identifier.
    /// </summary>
    [JsonPropertyName("campaignId")]
    public string CampaignId { get; set; } = string.Empty;

    /// <summary>
    /// Project identifier.
    /// </summary>
    [JsonPropertyName("projectId")]
    public string ProjectId { get; set; } = string.Empty;

    /// <summary>
    /// Configuration hash at checkpoint creation.
    /// </summary>
    [JsonPropertyName("configurationHash")]
    public string ConfigurationHash { get; set; } = string.Empty;

    /// <summary>
    /// Source revision at checkpoint.
    /// </summary>
    [JsonPropertyName("sourceRevision")]
    public string SourceRevision { get; set; } = string.Empty;

    /// <summary>
    /// Tool used for the campaign.
    /// </summary>
    [JsonPropertyName("tool")]
    public string Tool { get; set; } = string.Empty;

    /// <summary>
    /// Tool version.
    /// </summary>
    [JsonPropertyName("toolVersion")]
    public string ToolVersion { get; set; } = string.Empty;

    /// <summary>
    /// Timestamp when checkpoint was created.
    /// </summary>
    [JsonPropertyName("timestamp")]
    public DateTimeOffset Timestamp { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>
    /// Current campaign state.
    /// </summary>
    [JsonPropertyName("state")]
    public CampaignState State { get; set; } = new();

    /// <summary>
    /// Partial results accumulated so far.
    /// </summary>
    [JsonPropertyName("partialResults")]
    public PartialResults? PartialResults { get; set; }

    /// <summary>
    /// SHA-256 hash of this checkpoint for integrity verification.
    /// </summary>
    [JsonPropertyName("checkpointHash")]
    public string CheckpointHash { get; set; } = string.Empty;

    /// <summary>
    /// Computes SHA-256 hash of checkpoint content.
    /// </summary>
    public string ComputeHash()
    {
        var content = new
        {
            CampaignId,
            ProjectId,
            ConfigurationHash,
            SourceRevision,
            Tool,
            ToolVersion,
            Timestamp,
            State,
            PartialResults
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

    /// <summary>
    /// Validates checkpoint integrity.
    /// </summary>
    public bool ValidateIntegrity()
    {
        var computedHash = ComputeHash();
        return computedHash == CheckpointHash;
    }
}

/// <summary>
/// Campaign execution state for checkpointing.
/// </summary>
public sealed class CampaignState
{
    /// <summary>
    /// Current phase of execution.
    /// </summary>
    [JsonPropertyName("phase")]
    public string Phase { get; set; } = "initialized";

    /// <summary>
    /// Current shard/index being processed.
    /// </summary>
    [JsonPropertyName("currentShard")]
    public int CurrentShard { get; set; } = 0;

    /// <summary>
    /// Total shards.
    /// </summary>
    [JsonPropertyName("totalShards")]
    public int TotalShards { get; set; } = 1;

    /// <summary>
    /// Mutants processed so far.
    /// </summary>
    [JsonPropertyName("mutantsProcessed")]
    public int MutantsProcessed { get; set; } = 0;

    /// <summary>
    /// Mutants killed so far.
    /// </summary>
    [JsonPropertyName("mutantsKilled")]
    public int MutantsKilled { get; set; } = 0;

    /// <summary>
    /// Mutants survived so far.
    /// </summary>
    [JsonPropertyName("mutantsSurvived")]
    public int MutantsSurvived { get; set; } = 0;

    /// <summary>
    /// Last successful mutant index.
    /// </summary>
    [JsonPropertyName("lastSuccessfulIndex")]
    public int LastSuccessfulIndex { get; set; } = -1;

    /// <summary>
    /// Error count.
    /// </summary>
    [JsonPropertyName("errorCount")]
    public int ErrorCount { get; set; } = 0;
}

/// <summary>
/// Partial mutation results for checkpointing.
/// </summary>
public sealed class PartialResults
{
    /// <summary>
    /// Population counts so far.
    /// </summary>
    [JsonPropertyName("population")]
    public PopulationSnapshot Population { get; set; } = new();

    /// <summary>
    /// Individual mutant results (for tools that support incremental).
    /// </summary>
    [JsonPropertyName("mutantResults")]
    public List<MutantResultSnapshot> MutantResults { get; set; } = new();
}

/// <summary>
/// Population snapshot for checkpointing.
/// </summary>
public sealed class PopulationSnapshot
{
    [JsonPropertyName("totalGenerated")]
    public int TotalGenerated { get; set; }

    [JsonPropertyName("killed")]
    public int Killed { get; set; }

    [JsonPropertyName("survived")]
    public int Survived { get; set; }

    [JsonPropertyName("timedOut")]
    public int TimedOut { get; set; }

    [JsonPropertyName("noCoverage")]
    public int NoCoverage { get; set; }

    [JsonPropertyName("compileError")]
    public int CompileError { get; set; }

    [JsonPropertyName("runtimeError")]
    public int RuntimeError { get; set; }

    [JsonPropertyName("excluded")]
    public int Excluded { get; set; }

    [JsonPropertyName("cancelled")]
    public int Cancelled { get; set; }

    [JsonPropertyName("equivalentSuspected")]
    public int EquivalentSuspected { get; set; }

    [JsonPropertyName("equivalentProven")]
    public int EquivalentProven { get; set; }

    [JsonPropertyName("unknown")]
    public int Unknown { get; set; }
}

/// <summary>
/// Individual mutant result snapshot.
/// </summary>
public sealed class MutantResultSnapshot
{
    [JsonPropertyName("mutantId")]
    public string MutantId { get; set; } = string.Empty;

    [JsonPropertyName("outcome")]
    public string Outcome { get; set; } = string.Empty;

    [JsonPropertyName("test")]
    public string? Test { get; set; }

    [JsonPropertyName("durationMs")]
    public long DurationMs { get; set; }
}