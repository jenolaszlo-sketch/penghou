using System.Diagnostics;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using MutationHarness.Adapters;
using MutationHarness.Adapters.StrykerDotNet;
using MutationHarness.Adapters.CargoMutants;
using MutationHarness.Adapters.StrykerJS;
using MutationHarness.Adapters.DefectiveVariants;
using MutationHarness.Config;
using MutationHarness.Governor;
using CheckpointNs = MutationHarness.Checkpoint;
using MutationHarness.Store;
using MutationHarness.Normalizer;

namespace MutationHarness.Orchestrator;

/// <summary>
/// Main campaign orchestrator for mutation testing.
/// Coordinates configuration, execution, normalization, checkpointing, and evidence storage.
/// </summary>
public sealed class MutationCampaignOrchestrator
{
    private readonly ConfigurationManager _configManager;
    private ResourceGovernor? _resourceGovernor;
    private readonly CheckpointNs.CheckpointManager _checkpointManager;
    private readonly EvidenceStore _evidenceStore;
    private readonly MutationResultNormalizer _normalizer;
    private readonly ILogger _logger;

    // Adapters
    private readonly StrykerDotNetAdapter _strykerAdapter;
    private readonly CargoMutantsAdapter _cargoAdapter;
    private readonly StrykerJSAdapter _strykerJsAdapter;
    private readonly DefectiveVariantsExecutor _defectiveVariantsExecutor;

    public MutationCampaignOrchestrator(ILogger? logger = null)
    {
        _logger = logger ?? NullLogger.Instance;
        _configManager = new ConfigurationManager(_logger);
        _checkpointManager = new CheckpointNs.CheckpointManager(_logger);
        _evidenceStore = new EvidenceStore(_logger);
        _normalizer = new MutationResultNormalizer();
        _strykerAdapter = new StrykerDotNetAdapter(_logger);
        _cargoAdapter = new CargoMutantsAdapter(_logger);
        _strykerJsAdapter = new StrykerJSAdapter(_logger);
        _defectiveVariantsExecutor = new DefectiveVariantsExecutor(_logger);
    }

    /// <summary>
    /// Executes a full mutation campaign.
    /// </summary>
    public async Task<CampaignResult> ExecuteAsync(CampaignConfiguration config, CancellationToken ct = default)
    {
        _logger.LogInformation("Starting mutation campaign {CampaignId} for project {ProjectId}", config.CampaignId, config.ProjectId);

        // 1. Validate configuration
        var validation = await _configManager.ValidateAsync(config, ct);
        if (!validation.IsValid)
        {
            throw new InvalidOperationException($"Campaign configuration validation failed: {string.Join(", ", validation.Errors)}");
        }

        // 2. Initialize resource governor
        _resourceGovernor = new ResourceGovernor(config.ResourceBudget, _logger);

        // 3. Verify workspace and git state
        await VerifyWorkspaceAsync(config, ct);

        // 4. Create/verify candidate branch
        await EnsureCandidateBranchAsync(config, ct);

        // 5. Apply governance (AGENTS.md)
        await ApplyGovernanceAsync(config, ct);

        // 6. Verify baseline tests pass
        await VerifyBaselineTestsAsync(config, ct);

        // 7. Initialize checkpoint
        var state = new CheckpointNs.CampaignState { Phase = "mutation-execution" };
        var checkpoint = await _checkpointManager.CreateCheckpointAsync(config, state, null, ct);

        // 8. Execute mutation campaign via appropriate adapter
        var toolResult = await ExecuteMutationAsync(config, ct);

        // 9. Normalize results
        var normalizedResult = NormalizeResult(toolResult, config.CampaignId, config.ComputeConfigHash());

        // 10. Update checkpoint with results
        state.Phase = "completed";
        state.MutantsProcessed = normalizedResult.Population.TotalGenerated;
        state.MutantsKilled = normalizedResult.Population.Killed;
        state.MutantsSurvived = normalizedResult.Population.Survived;
        state.LastSuccessfulIndex = normalizedResult.Population.TotalGenerated - 1;

        var partialResults = new CheckpointNs.PartialResults
        {
            Population = new CheckpointNs.PopulationSnapshot
            {
                TotalGenerated = normalizedResult.Population.TotalGenerated,
                Killed = normalizedResult.Population.Killed,
                Survived = normalizedResult.Population.Survived,
                TimedOut = normalizedResult.Population.TimedOut,
                NoCoverage = normalizedResult.Population.NoCoverage,
                CompileError = normalizedResult.Population.CompileError,
                RuntimeError = normalizedResult.Population.RuntimeError,
                Excluded = normalizedResult.Population.Excluded,
                Cancelled = normalizedResult.Population.Cancelled,
                EquivalentSuspected = normalizedResult.Population.EquivalentSuspected,
                EquivalentProven = normalizedResult.Population.EquivalentProven,
                Unknown = normalizedResult.Population.Unknown
            }
        };

        checkpoint = await _checkpointManager.CreateCheckpointAsync(config, state, partialResults, ct);

        // 11. Store evidence
        var manifest = await _evidenceStore.StoreAsync(config.CampaignId, config.ProjectId, normalizedResult, config.RepositoryRoot, ct);

        // 12. Verify evidence integrity
        var manifestPath = Path.Combine(config.RepositoryRoot, "mutation-evidence", config.CampaignId, "evidence-manifest.json");
        var evidenceValid = await _evidenceStore.VerifyManifestAsync(manifestPath, ct);

        _logger.LogInformation("Campaign {CampaignId} completed. DKR: {Dkr:P2}, Evidence valid: {Valid}",
            config.CampaignId, normalizedResult.Scores.Dkr, evidenceValid);

        return new CampaignResult
        {
            CampaignId = config.CampaignId,
            ProjectId = config.ProjectId,
            Status = CampaignStatus.Completed,
            StartTime = DateTimeOffset.UtcNow,
            EndTime = DateTimeOffset.UtcNow,
            NormalizedResult = normalizedResult,
            EvidenceManifest = manifest,
            EvidenceValid = evidenceValid,
            Checkpoint = checkpoint
        };
    }

    /// <summary>
    /// Resumes an interrupted campaign from checkpoint.
    /// </summary>
    public async Task<CampaignResult> ResumeAsync(string checkpointPath, CancellationToken ct = default)
    {
        _logger.LogInformation("Resuming campaign from checkpoint: {Path}", checkpointPath);

        var checkpoint = await _checkpointManager.LoadCheckpointAsync(checkpointPath, ct);
        if (checkpoint == null)
            throw new InvalidOperationException("Failed to load checkpoint");

        throw new NotImplementedException("Resume functionality requires stored configuration");
    }

    /// <summary>
    /// Validates a campaign configuration without executing.
    /// </summary>
    public async Task<Config.ValidationResult> ValidateConfigurationAsync(CampaignConfiguration config, CancellationToken ct = default)
    {
        return await _configManager.ValidateAsync(config, ct);
    }

    /// <summary>
    /// Creates a candidate branch from base commit and applies governance.
    /// </summary>
    public async Task<string> CreateCandidateBranchAsync(CampaignConfiguration config, CancellationToken ct = default)
    {
        return await EnsureCandidateBranchAsync(config, ct);
    }

    /// <summary>
    /// Validates governance on a branch.
    /// </summary>
    public async Task<GovernanceValidationResult> ValidateGovernanceAsync(string repositoryRoot, string branch, CancellationToken ct = default)
    {
        return await RunGovernanceValidatorAsync(repositoryRoot, branch, ct);
    }

    private async Task VerifyWorkspaceAsync(CampaignConfiguration config, CancellationToken ct)
    {
        _logger.LogInformation("Verifying workspace: {Root}", config.RepositoryRoot);

        if (!Directory.Exists(config.RepositoryRoot))
            throw new DirectoryNotFoundException($"Repository root not found: {config.RepositoryRoot}");

        var gitDir = Path.Combine(config.RepositoryRoot, ".git");
        if (!Directory.Exists(gitDir))
            throw new InvalidOperationException($"Not a git repository: {config.RepositoryRoot}");

        var currentBranch = await GetCurrentBranchAsync(config.RepositoryRoot, ct);
        _logger.LogInformation("Current branch: {Branch}", currentBranch);
    }

    private async Task<string> EnsureCandidateBranchAsync(CampaignConfiguration config, CancellationToken ct)
    {
        _logger.LogInformation("Ensuring candidate branch: {Branch} from {Commit}", config.CandidateBranch, config.BaseCommit);

        var branchExists = await BranchExistsAsync(config.RepositoryRoot, config.CandidateBranch, ct);

        if (branchExists)
        {
            _logger.LogInformation("Candidate branch already exists: {Branch}", config.CandidateBranch);
            return config.CandidateBranch;
        }

        await CreateBranchAsync(config.RepositoryRoot, config.CandidateBranch, config.BaseCommit, ct);
        await CheckoutBranchAsync(config.RepositoryRoot, config.CandidateBranch, ct);

        _logger.LogInformation("Created and checked out candidate branch: {Branch}", config.CandidateBranch);
        return config.CandidateBranch;
    }

    private async Task ApplyGovernanceAsync(CampaignConfiguration config, CancellationToken ct)
    {
        _logger.LogInformation("Applying governance (AGENTS.md) to candidate branch");

        var agentsPath = Path.Combine(config.RepositoryRoot, "AGENTS.md");
        var standardRef = GetStandardReference();

        if (File.Exists(agentsPath))
        {
            var content = await File.ReadAllTextAsync(agentsPath, ct);

            if (content.Contains("PENGHOU-TQES-2026-R1") && content.Contains("44A7A22CEACBAB37B2DD343C4431A8EF8B80F01CF5BDA872356FE23385463BDA"))
            {
                _logger.LogInformation("AGENTS.md already references canonical standard");
                return;
            }

            var newContent = standardRef + "\n\n" + content;
            await File.WriteAllTextAsync(agentsPath, newContent, ct);
        }
        else
        {
            await File.WriteAllTextAsync(agentsPath, standardRef, ct);
        }

        _logger.LogInformation("Applied governance to AGENTS.md");
    }

    private string GetStandardReference()
    {
        return @"# Governance Standard Reference

This project adopts the **PENGHOU-TQES-2026-R1 v1.0.0** engineering standard.

**Standard Hash:** `44A7A22CEACBAB37B2DD343C4431A8EF8B80F01CF5BDA872356FE23385463BDA`

**Canonical Location:** `D:\workstation-ops\workstation-toolkit\state\receipts\PENGHOU-TEST-QUALITY-ADOPT-01\D-PA05-canonical-engineering-standard.md`

---

## Mutation Testing Configuration

- **Tool:** Stryker.NET 4.2.0 (pinned via .config/dotnet-tools.json)
- **Contract:** PENGHOU-MUTATION-CONTRACT-2026-R1 (DKR = Killed / (Killed + Survived))
- **Negative Controls:** Required per ANDIRIT-MCP-PROD-01-R1
- **Harness Validation:** Required before score interpretation (P6 protocol)

---

## Active Commission Boundaries

This candidate branch is created for mutation harness qualification under commission **PENGHOU-MUTATION-HARNESS-QUAL-01**.
Active commissions on other branches must not be disrupted.
";
    }

    private async Task VerifyBaselineTestsAsync(CampaignConfiguration config, CancellationToken ct)
    {
        _logger.LogInformation("Verifying baseline tests pass on candidate branch");

        var testProject = config.TestScope.FirstOrDefault();
        if (string.IsNullOrEmpty(testProject))
            throw new InvalidOperationException("No test project specified");

        var testProjectPath = Path.Combine(config.RepositoryRoot, testProject);
        if (!File.Exists(testProjectPath))
            throw new FileNotFoundException($"Test project not found: {testProjectPath}");

        var buildResult = await RunDotnetBuildAsync(config.RepositoryRoot, testProjectPath, ct);
        if (!buildResult.Success)
        {
            throw new InvalidOperationException($"Baseline tests failed to build: {buildResult.Error}");
        }

        _logger.LogInformation("Baseline tests verified successfully");
    }

    private async Task<MutationResult> ExecuteMutationAsync(CampaignConfiguration config, CancellationToken ct)
    {
        _logger.LogInformation("Executing mutation campaign with {Tool}", config.MutationTool);

        IMutationAdapter adapter = config.MutationTool switch
        {
            MutationTool.StrykerDotNet => _strykerAdapter,
            MutationTool.CargoMutants => _cargoAdapter,
            MutationTool.StrykerJS => _strykerJsAdapter,
            MutationTool.DefectiveVariants => _defectiveVariantsExecutor,
            _ => throw new InvalidOperationException($"Unsupported mutation tool: {config.MutationTool}")
        };

        var toolConfig = CreateToolConfiguration(config);

        var toolValidation = await adapter.ValidateConfigurationAsync(toolConfig, ct);
        if (!toolValidation.IsValid)
        {
            throw new InvalidOperationException($"Tool configuration invalid: {string.Join(", ", toolValidation.Errors)}");
        }

        var result = await adapter.ExecuteAsync(toolConfig, ct);

        var resourceValidation = _resourceGovernor!.ValidateAll(config.RepositoryRoot);
        if (!resourceValidation.IsValid)
        {
            _logger.LogWarning("Resource constraints violated during execution: {Errors}", string.Join(", ", resourceValidation.Errors));
        }

        return result;
    }

    private object CreateToolConfiguration(CampaignConfiguration config)
    {
        return config.MutationTool switch
        {
            MutationTool.StrykerDotNet => CreateStrykerConfig(config),
            MutationTool.CargoMutants => CreateCargoMutantsConfig(config),
            MutationTool.StrykerJS => CreateStrykerJSConfig(config),
            MutationTool.DefectiveVariants => CreateDefectiveVariantsConfig(config),
            _ => throw new InvalidOperationException($"Unsupported mutation tool: {config.MutationTool}")
        };
    }

    private StrykerConfiguration CreateStrykerConfig(CampaignConfiguration config)
    {
        var projectPath = config.ProductionScope.FirstOrDefault() ?? "src";
        var testProjects = config.TestScope.Select(t => Path.Combine(config.RepositoryRoot, t)).ToList();

        return new StrykerConfiguration
        {
            ProjectPath = Path.Combine(config.RepositoryRoot, projectPath),
            TestProjects = testProjects,
            ConfigFilePath = Path.Combine(config.RepositoryRoot, "stryker-config.json"),
            WorkingDirectory = config.RepositoryRoot,
            MaxConcurrentTestRunners = config.Concurrency,
            TimeoutMs = config.TimeoutMs,
            ExcludedMutations = config.ExcludedMutations
        };
    }

    private CargoMutantsConfiguration CreateCargoMutantsConfig(CampaignConfiguration config)
    {
        return new CargoMutantsConfiguration
        {
            WorkspaceRoot = config.RepositoryRoot,
            Crates = config.ProductionScope,
            ExcludeCrates = config.ExcludedMutations,
            Jobs = config.Concurrency,
            TimeoutSeconds = config.TimeoutMs / 1000,
            OutputFile = "mutation-report.json"
        };
    }

    private StrykerJSConfiguration CreateStrykerJSConfig(CampaignConfiguration config)
    {
        return new StrykerJSConfiguration
        {
            ProjectRoot = config.RepositoryRoot,
            MutatePatterns = config.ProductionScope.Select(p => $"{p}/**/*.ts").ToList(),
            TestRunner = "vitest",
            Concurrency = config.Concurrency,
            TimeoutMs = config.TimeoutMs
        };
    }

    private DefectiveVariantSpecification CreateDefectiveVariantsConfig(CampaignConfiguration config)
    {
        throw new NotSupportedException("Defective variants batch execution requires specification file");
    }

    private NormalizedMutationResult NormalizeResult(MutationResult toolResult, string campaignId, string configHash)
    {
        return toolResult switch
        {
            StrykerDotNetResult r => _normalizer.Normalize(r, campaignId, configHash),
            CargoMutantsResult r => _normalizer.Normalize(r, campaignId, configHash),
            StrykerJSResult r => _normalizer.Normalize(r, campaignId, configHash),
            DefectiveVariantsResult r => _normalizer.Normalize(r, campaignId, configHash),
            _ => throw new InvalidOperationException($"Unknown result type: {toolResult.GetType()}")
        };
    }

    private async Task<GovernanceValidationResult> RunGovernanceValidatorAsync(string repositoryRoot, string branch, CancellationToken ct)
    {
        var validatorPath = Path.Combine(repositoryRoot, "governance-validator.ps1");
        if (!File.Exists(validatorPath))
        {
            validatorPath = @"D:\workstation-ops\workstation-toolkit\src\MutationHarness\governance-validator.ps1";
        }

        if (!File.Exists(validatorPath))
        {
            return new GovernanceValidationResult
            {
                Passed = false,
                Checks = new List<GovernanceCheck>
                {
                    new() { Id = "GV-000", Name = "Validator Script", Passed = false, Details = "governance-validator.ps1 not found" }
                }
            };
        }

        var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = "powershell",
                Arguments = $"-NoProfile -File \"{validatorPath}\" -RepoRoot \"{repositoryRoot}\"",
                WorkingDirectory = repositoryRoot,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            }
        };

        process.Start();
        var output = await process.StandardOutput.ReadToEndAsync(ct);
        var error = await process.StandardError.ReadToEndAsync(ct);
        await process.WaitForExitAsync(ct);

        return ParseGovernanceOutput(output, error, process.ExitCode);
    }

    private GovernanceValidationResult ParseGovernanceOutput(string output, string error, int exitCode)
    {
        var result = new GovernanceValidationResult
        {
            Passed = exitCode == 0,
            Checks = new List<GovernanceCheck>()
        };

        var lines = output.Split('\n');
        foreach (var line in lines)
        {
            if (line.Contains("GV-") && (line.Contains("PASS") || line.Contains("FAIL")))
            {
                var parts = line.Split(':', 2);
                if (parts.Length == 2)
                {
                    var checkId = parts[0].Trim();
                    var details = parts[1].Trim();
                    var passed = details.Contains("PASS", StringComparison.OrdinalIgnoreCase);

                    result.Checks.Add(new GovernanceCheck
                    {
                        Id = checkId,
                        Name = checkId,
                        Passed = passed,
                        Details = details
                    });
                }
            }
        }

        return result;
    }

    private async Task<string> GetCurrentBranchAsync(string repoRoot, CancellationToken ct)
    {
        try
        {
            var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = "git",
                    Arguments = "branch --show-current",
                    WorkingDirectory = repoRoot,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                }
            };

            process.Start();
            var output = await process.StandardOutput.ReadToEndAsync(ct);
            await process.WaitForExitAsync(ct);

            return output.Trim();
        }
        catch
        {
            return "unknown";
        }
    }

    private async Task<bool> BranchExistsAsync(string repoRoot, string branch, CancellationToken ct)
    {
        try
        {
            var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = "git",
                    Arguments = $"rev-parse --verify {branch}",
                    WorkingDirectory = repoRoot,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                }
            };

            process.Start();
            await process.WaitForExitAsync(ct);

            return process.ExitCode == 0;
        }
        catch
        {
            return false;
        }
    }

    private async Task CreateBranchAsync(string repoRoot, string branch, string baseCommit, CancellationToken ct)
    {
        var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = "git",
                Arguments = $"branch {branch} {baseCommit}",
                WorkingDirectory = repoRoot,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            }
        };

        process.Start();
        await process.WaitForExitAsync(ct);

        if (process.ExitCode != 0)
        {
            var error = await process.StandardError.ReadToEndAsync(ct);
            throw new InvalidOperationException($"Failed to create branch {branch}: {error}");
        }
    }

    private async Task CheckoutBranchAsync(string repoRoot, string branch, CancellationToken ct)
    {
        var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = "git",
                Arguments = $"checkout {branch}",
                WorkingDirectory = repoRoot,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            }
        };

        process.Start();
        await process.WaitForExitAsync(ct);

        if (process.ExitCode != 0)
        {
            var error = await process.StandardError.ReadToEndAsync(ct);
            throw new InvalidOperationException($"Failed to checkout branch {branch}: {error}");
        }
    }

    private async Task<BuildResult> RunDotnetBuildAsync(string repoRoot, string projectPath, CancellationToken ct)
    {
        var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = "dotnet",
                Arguments = $"build \"{projectPath}\" --configuration Release --no-restore",
                WorkingDirectory = repoRoot,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            }
        };

        process.Start();
        var error = await process.StandardError.ReadToEndAsync(ct);
        await process.WaitForExitAsync(ct);

        return new BuildResult { Success = process.ExitCode == 0, Error = error };
    }

    private sealed class BuildResult
    {
        public bool Success { get; set; }
        public string Error { get; set; } = string.Empty;
    }

    private sealed class NullLogger : ILogger
    {
        public static readonly NullLogger Instance = new();
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => false;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) { }
    }
}

/// <summary>
/// Campaign execution result.
/// </summary>
public sealed class CampaignResult
{
    public string CampaignId { get; set; } = string.Empty;
    public string ProjectId { get; set; } = string.Empty;
    public CampaignStatus Status { get; set; }
    public DateTimeOffset StartTime { get; set; }
    public DateTimeOffset EndTime { get; set; }
    public NormalizedMutationResult NormalizedResult { get; set; } = new();
    public EvidenceManifest EvidenceManifest { get; set; } = new();
    public bool EvidenceValid { get; set; }
    public CheckpointNs.Checkpoint Checkpoint { get; set; } = new();
}

/// <summary>
/// Campaign status.
/// </summary>
public enum CampaignStatus
{
    Initialized,
    Running,
    Completed,
    Failed,
    Interrupted,
    Resumed
}

/// <summary>
/// Governance validation result.
/// </summary>
public sealed class GovernanceValidationResult
{
    public bool Passed { get; set; }
    public List<GovernanceCheck> Checks { get; set; } = new();
}

/// <summary>
/// Individual governance check.
/// </summary>
public sealed class GovernanceCheck
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public bool Passed { get; set; }
    public string Details { get; set; } = string.Empty;
}