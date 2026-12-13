using System.Text.Json;
using System.Text.Json.Serialization;
using MutationHarness.Config;

namespace MutationHarness.Cli;

/// <summary>
/// Versioned campaign configuration file (Phase C.2).
///
/// Production and test targets must be EXPLICIT. The CLI never silently
/// chooses between multiple plausible candidates.
/// </summary>
public sealed class CampaignFile
{
    [JsonPropertyName("schemaVersion")]
    public string SchemaVersion { get; set; } = "1.0.0";

    /// <summary>Canonical repository identity (path or remote URL).</summary>
    [JsonPropertyName("repository")]
    public string Repository { get; set; } = string.Empty;

    /// <summary>Source revision (git SHA) the campaign is bound to.</summary>
    [JsonPropertyName("sourceRevision")]
    public string SourceRevision { get; set; } = string.Empty;

    /// <summary>Explicit production target (project file or directory). REQUIRED.</summary>
    [JsonPropertyName("productionTarget")]
    public string ProductionTarget { get; set; } = string.Empty;

    /// <summary>Explicit test target (test project file). REQUIRED.</summary>
    [JsonPropertyName("testTarget")]
    public string TestTarget { get; set; } = string.Empty;

    /// <summary>Adapter selection.</summary>
    [JsonPropertyName("adapter")]
    public string Adapter { get; set; } = "StrykerDotNet";

    /// <summary>Mutation tool identity and version.</summary>
    [JsonPropertyName("toolVersion")]
    public string ToolVersion { get; set; } = string.Empty;

    /// <summary>Execution boundary: in-process or child-process.</summary>
    [JsonPropertyName("executionBoundary")]
    public string ExecutionBoundary { get; set; } = "in-process";

    /// <summary>Require explicit mutant-activation verification.</summary>
    [JsonPropertyName("requireActivationVerification")]
    public bool RequireActivationVerification { get; set; }

    /// <summary>Resource budgets and concurrency limits.</summary>
    [JsonPropertyName("budgets")]
    public BudgetFile Budgets { get; set; } = new();

    /// <summary>Campaign selection (all, or a bounded subset).</summary>
    [JsonPropertyName("selection")]
    public SelectionFile Selection { get; set; } = new();

    /// <summary>Evidence destination (must be an explicit path).</summary>
    [JsonPropertyName("evidenceDestination")]
    public string EvidenceDestination { get; set; } = string.Empty;

    /// <summary>Artifact retention policy.</summary>
    [JsonPropertyName("artifactRetention")]
    public string ArtifactRetention { get; set; } = "retain-compact-evidence";

    public sealed class BudgetFile
    {
        [JsonPropertyName("maxMemoryMB")] public int MaxMemoryMB { get; set; } = 8192;
        [JsonPropertyName("maxDiskMB")] public int MaxDiskMB { get; set; } = 30720;
        [JsonPropertyName("maxWallClockMinutes")] public int MaxWallClockMinutes { get; set; } = 240;
        [JsonPropertyName("maxConcurrency")] public int MaxConcurrency { get; set; } = 4;
        [JsonPropertyName("timeoutMs")] public int TimeoutMs { get; set; } = 60000;
    }

    public sealed class SelectionFile
    {
        [JsonPropertyName("mode")] public string Mode { get; set; } = "bounded";
        [JsonPropertyName("maxMutants")] public int MaxMutants { get; set; } = 0; // 0 = unbounded only when mode=all
    }

    /// <summary>Loads and structurally validates the file. Does NOT resolve targets.</summary>
    public static (CampaignFile? File, List<string> Errors) Load(string path)
    {
        if (!File.Exists(path))
            return (null, new List<string> { $"campaign file not found: {path}" });

        CampaignFile? file;
        try
        {
            var json = File.ReadAllText(path);
            file = JsonSerializer.Deserialize<CampaignFile>(json, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true,
                ReadCommentHandling = JsonCommentHandling.Skip,
                AllowTrailingCommas = true
            });
        }
        catch (Exception ex)
        {
            return (null, new List<string> { $"campaign file is not valid JSON: {ex.Message}" });
        }

        if (file is null)
            return (null, new List<string> { "campaign file deserialized to null" });

        if (file.SchemaVersion != HarnessIdentity.AdapterSchemaVersion)
            return (null, new List<string> { $"unsupported schemaVersion '{file.SchemaVersion}'; expected '{HarnessIdentity.AdapterSchemaVersion}'" });

        return (file, new List<string>());
    }

    /// <summary>
    /// Validates configuration before any expensive operation, including
    /// rejecting ambiguous multi-candidate production/test targets.
    /// </summary>
    public List<string> Validate()
    {
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(Repository)) errors.Add("repository is required");
        if (string.IsNullOrWhiteSpace(SourceRevision)) errors.Add("sourceRevision is required");
        else if (SourceRevision.Length != 40) errors.Add("sourceRevision must be a 40-character git SHA");

        // Ambiguity rejection: explicit targets are mandatory, never guessed.
        if (string.IsNullOrWhiteSpace(ProductionTarget))
            errors.Add("productionTarget is required; the CLI refuses to guess between candidates");
        if (string.IsNullOrWhiteSpace(TestTarget))
            errors.Add("testTarget is required; the CLI refuses to guess between candidates");
        if (string.IsNullOrWhiteSpace(EvidenceDestination))
            errors.Add("evidenceDestination is required");
        if (string.IsNullOrWhiteSpace(ToolVersion))
            errors.Add("toolVersion is required (pinned tool identity)");

        if (!Enum.TryParse<MutationTool>(Adapter, ignoreCase: true, out _))
            errors.Add($"unknown adapter '{Adapter}'; expected one of {string.Join(", ", Enum.GetNames<MutationTool>())}");

        if (!IsKnownBoundary(ExecutionBoundary))
            errors.Add($"unknown executionBoundary '{ExecutionBoundary}'; expected in-process or child-process");

        var budgetsErrors = Budgets.Validate();
        errors.AddRange(budgetsErrors);

        var selectionErrors = Selection.Validate();
        errors.AddRange(selectionErrors);

        return errors;
    }

    public static bool IsKnownBoundary(string boundary)
        => boundary is "in-process" or "child-process";

    public MutationTool Tool => Enum.TryParse<MutationTool>(Adapter, ignoreCase: true, out var t) ? t : MutationTool.DefectiveVariants;

    public ResourceBudget ToResourceBudget() => new()
    {
        MaxMemoryMB = Budgets.MaxMemoryMB,
        MaxDiskMB = Budgets.MaxDiskMB,
        MaxWallClockMinutes = Budgets.MaxWallClockMinutes,
        MaxConcurrency = Budgets.MaxConcurrency
    };

    public static List<string> ValidateBudget(BudgetFile b)
    {
        var e = new List<string>();
        if (b is null) { e.Add("budgets is required"); return e; }
        if (b.MaxMemoryMB < 512) e.Add("budgets.maxMemoryMB must be >= 512");
        if (b.MaxDiskMB < 1024) e.Add("budgets.maxDiskMB must be >= 1024");
        if (b.MaxWallClockMinutes < 10) e.Add("budgets.maxWallClockMinutes must be >= 10");
        if (b.MaxConcurrency is < 1 or > 16) e.Add("budgets.maxConcurrency must be 1..16");
        if (b.TimeoutMs < 1000) e.Add("budgets.timeoutMs must be >= 1000");
        return e;
    }
}

public static class BudgetFileExtensions
{
    public static List<string> Validate(this CampaignFile.BudgetFile b) => CampaignFile.ValidateBudget(b);
    public static List<string> Validate(this CampaignFile.SelectionFile s)
    {
        var e = new List<string>();
        if (s is null) { e.Add("selection is required"); return e; }
        if (s.Mode is not ("all" or "bounded")) e.Add("selection.mode must be 'all' or 'bounded'");
        if (s.Mode == "bounded" && s.MaxMutants < 1) e.Add("selection.maxMutants must be >= 1 when mode is 'bounded'");
        if (s.MaxMutants < 0) e.Add("selection.maxMutants must be >= 0");
        return e;
    }
}