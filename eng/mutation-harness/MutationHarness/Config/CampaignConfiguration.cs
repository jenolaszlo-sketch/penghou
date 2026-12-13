using System.Text.Json;
using System.Text.Json.Serialization;

namespace MutationHarness.Config;

/// <summary>
/// Campaign configuration for mutation testing.
/// </summary>
public sealed class CampaignConfiguration
{
    /// <summary>
    /// Unique campaign identifier.
    /// </summary>
    [JsonPropertyName("campaignId")]
    public string CampaignId { get; set; } = string.Empty;

    /// <summary>
    /// Project identifier (from governance registry).
    /// </summary>
    [JsonPropertyName("projectId")]
    public string ProjectId { get; set; } = string.Empty;

    /// <summary>
    /// Base commit SHA for the campaign.
    /// </summary>
    [JsonPropertyName("baseCommit")]
    public string BaseCommit { get; set; } = string.Empty;

    /// <summary>
    /// Target branch (e.g., "main", "pub-01").
    /// </summary>
    [JsonPropertyName("targetBranch")]
    public string TargetBranch { get; set; } = string.Empty;

    /// <summary>
    /// Candidate branch name (e.g., "governance/tqes-v1.0.0-adoption").
    /// </summary>
    [JsonPropertyName("candidateBranch")]
    public string CandidateBranch { get; set; } = string.Empty;

    /// <summary>
    /// Mutation tool to use.
    /// </summary>
    [JsonPropertyName("mutationTool")]
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public MutationTool MutationTool { get; set; }

    /// <summary>
    /// Pinned tool version.
    /// </summary>
    [JsonPropertyName("toolVersion")]
    public string ToolVersion { get; set; } = string.Empty;

    /// <summary>
    /// Production scope (projects/files to mutate).
    /// </summary>
    [JsonPropertyName("productionScope")]
    public List<string> ProductionScope { get; set; } = new();

    /// <summary>
    /// Test scope (test projects to execute).
    /// </summary>
    [JsonPropertyName("testScope")]
    public List<string> TestScope { get; set; } = new();

    /// <summary>
    /// Enabled mutation operators.
    /// </summary>
    [JsonPropertyName("mutationOperators")]
    public List<string> MutationOperators { get; set; } = new();

    /// <summary>
    /// Excluded mutation operators.
    /// </summary>
    [JsonPropertyName("excludedMutations")]
    public List<string> ExcludedMutations { get; set; } = new();

    /// <summary>
    /// Maximum concurrent test runners.
    /// </summary>
    [JsonPropertyName("concurrency")]
    public int Concurrency { get; set; } = 4;

    /// <summary>
    /// Per-test timeout in milliseconds.
    /// </summary>
    [JsonPropertyName("timeoutMs")]
    public int TimeoutMs { get; set; } = 60000;

    /// <summary>
    /// Resource budget for the campaign.
    /// </summary>
    [JsonPropertyName("resourceBudget")]
    public ResourceBudget ResourceBudget { get; set; } = new();

    /// <summary>
    /// Checkpoint interval in minutes.
    /// </summary>
    [JsonPropertyName("checkpointIntervalMinutes")]
    public int CheckpointIntervalMinutes { get; set; } = 30;

    /// <summary>
    /// Repository root path.
    /// </summary>
    [JsonPropertyName("repositoryRoot")]
    public string RepositoryRoot { get; set; } = string.Empty;

    /// <summary>
    /// Validates the campaign configuration.
    /// </summary>
    public ValidationResult Validate()
    {
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(CampaignId))
            errors.Add("CampaignId is required");

        if (string.IsNullOrWhiteSpace(ProjectId))
            errors.Add("ProjectId is required");

        if (string.IsNullOrWhiteSpace(BaseCommit) || BaseCommit.Length != 40)
            errors.Add("BaseCommit must be a valid 40-character SHA");

        if (string.IsNullOrWhiteSpace(TargetBranch))
            errors.Add("TargetBranch is required");

        if (string.IsNullOrWhiteSpace(CandidateBranch))
            errors.Add("CandidateBranch is required");

        if (string.IsNullOrWhiteSpace(RepositoryRoot))
            errors.Add("RepositoryRoot is required");

        if (!Directory.Exists(RepositoryRoot))
            errors.Add($"RepositoryRoot does not exist: {RepositoryRoot}");

        if (!ProductionScope.Any())
            errors.Add("ProductionScope must have at least one entry");

        if (!TestScope.Any())
            errors.Add("TestScope must have at least one entry");

        if (Concurrency < 1 || Concurrency > 16)
            errors.Add("Concurrency must be between 1 and 16");

        if (TimeoutMs < 1000)
            errors.Add("TimeoutMs must be at least 1000");

        if (CheckpointIntervalMinutes < 1)
            errors.Add("CheckpointIntervalMinutes must be at least 1");

        var budgetValidation = ResourceBudget.Validate();
        if (!budgetValidation.IsValid)
            errors.AddRange(budgetValidation.Errors);

        return errors.Count == 0
            ? ValidationResult.Valid()
            : ValidationResult.Invalid(errors.ToArray());
    }

    /// <summary>
    /// Computes SHA-256 hash of the configuration (excluding volatile fields).
    /// </summary>
    public string ComputeConfigHash()
    {
        var configForHash = new
        {
            ProjectId,
            BaseCommit,
            TargetBranch,
            CandidateBranch,
            MutationTool,
            ToolVersion,
            ProductionScope,
            TestScope,
            MutationOperators,
            ExcludedMutations,
            Concurrency,
            TimeoutMs,
            ResourceBudget = new
            {
                ResourceBudget.MaxMemoryMB,
                ResourceBudget.MaxDiskMB,
                ResourceBudget.MaxWallClockMinutes,
                ResourceBudget.MaxConcurrency
            }
        };

        var json = JsonSerializer.Serialize(configForHash, new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        });

        using var sha256 = System.Security.Cryptography.SHA256.Create();
        var hash = sha256.ComputeHash(System.Text.Encoding.UTF8.GetBytes(json));
        return "sha256:" + Convert.ToHexString(hash).ToLowerInvariant();
    }
}

/// <summary>
/// Mutation tool enumeration.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum MutationTool
{
    StrykerDotNet,
    CargoMutants,
    StrykerJS,
    DefectiveVariants
}

/// <summary>
/// Resource budget for mutation campaigns.
/// </summary>
public sealed class ResourceBudget
{
    /// <summary>
    /// Maximum memory in MB.
    /// </summary>
    [JsonPropertyName("maxMemoryMB")]
    public int MaxMemoryMB { get; set; } = 8192;

    /// <summary>
    /// Maximum disk space in MB.
    /// </summary>
    [JsonPropertyName("maxDiskMB")]
    public int MaxDiskMB { get; set; } = 30720;

    /// <summary>
    /// Maximum wall-clock time in minutes.
    /// </summary>
    [JsonPropertyName("maxWallClockMinutes")]
    public int MaxWallClockMinutes { get; set; } = 480;

    /// <summary>
    /// Maximum concurrent test runners.
    /// </summary>
    [JsonPropertyName("maxConcurrency")]
    public int MaxConcurrency { get; set; } = 4;

    /// <summary>
    /// Validates the resource budget.
    /// </summary>
    public ValidationResult Validate()
    {
        var errors = new List<string>();

        if (MaxMemoryMB < 512)
            errors.Add("MaxMemoryMB must be at least 512");

        if (MaxDiskMB < 1024)
            errors.Add("MaxDiskMB must be at least 1024");

        if (MaxWallClockMinutes < 10)
            errors.Add("MaxWallClockMinutes must be at least 10");

        if (MaxConcurrency < 1 || MaxConcurrency > 16)
            errors.Add("MaxConcurrency must be between 1 and 16");

        return errors.Count == 0
            ? ValidationResult.Valid()
            : ValidationResult.Invalid(errors.ToArray());
    }

    /// <summary>
    /// Gets default budget for project size.
    /// </summary>
    public static ResourceBudget ForProjectSize(ProjectSize size)
    {
        return size switch
        {
            ProjectSize.Small => new ResourceBudget { MaxMemoryMB = 4096, MaxDiskMB = 10240, MaxWallClockMinutes = 120, MaxConcurrency = 2 },
            ProjectSize.Medium => new ResourceBudget { MaxMemoryMB = 8192, MaxDiskMB = 20480, MaxWallClockMinutes = 240, MaxConcurrency = 4 },
            ProjectSize.Large => new ResourceBudget { MaxMemoryMB = 16384, MaxDiskMB = 40960, MaxWallClockMinutes = 480, MaxConcurrency = 4 },
            ProjectSize.VeryLarge => new ResourceBudget { MaxMemoryMB = 16384, MaxDiskMB = 61440, MaxWallClockMinutes = 480, MaxConcurrency = 4 },
            _ => new ResourceBudget()
        };
    }
}

/// <summary>
/// Project size categories for resource budgeting.
/// </summary>
public enum ProjectSize
{
    Small,
    Medium,
    Large,
    VeryLarge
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