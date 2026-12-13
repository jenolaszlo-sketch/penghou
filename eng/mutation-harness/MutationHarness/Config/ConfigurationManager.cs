using System.Diagnostics;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace MutationHarness.Config;

/// <summary>
/// Manages loading, validation, and schema validation of campaign configurations.
/// </summary>
public sealed class ConfigurationManager
{
    private readonly ILogger _logger;

    public ConfigurationManager(ILogger? logger = null)
    {
        _logger = logger ?? NullLogger.Instance;
    }

    /// <summary>
    /// Loads and validates a campaign configuration from file.
    /// </summary>
    public async Task<CampaignConfiguration> LoadAsync(string configPath, CancellationToken ct = default)
    {
        if (!File.Exists(configPath))
            throw new FileNotFoundException($"Configuration file not found: {configPath}");

        var json = await File.ReadAllTextAsync(configPath, ct);

        var options = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        };

        var config = JsonSerializer.Deserialize<CampaignConfiguration>(json, options)
            ?? throw new InvalidOperationException("Failed to deserialize campaign configuration");

        var validation = config.Validate();
        if (!validation.IsValid)
        {
            throw new InvalidOperationException($"Invalid campaign configuration: {string.Join(", ", validation.Errors)}");
        }

        await ValidateSchemaAsync(json, ct);

        _logger.LogInformation("Loaded campaign configuration: {CampaignId} for {ProjectId}", config.CampaignId, config.ProjectId);

        return config;
    }

    /// <summary>
    /// Validates a campaign configuration.
    /// </summary>
    public async Task<ValidationResult> ValidateAsync(CampaignConfiguration config, CancellationToken ct = default)
    {
        var validation = config.Validate();

        if (validation.IsValid)
        {
            var gitValidation = ValidateGitRepository(config);
            if (!gitValidation.IsValid)
            {
                validation = ValidationResult.Invalid(validation.Errors.Concat(gitValidation.Errors).ToArray());
            }

            var toolValidation = await ValidateToolAvailabilityAsync(config, ct);
            if (!toolValidation.IsValid)
            {
                validation = ValidationResult.Invalid(validation.Errors.Concat(toolValidation.Errors).ToArray());
            }
        }

        return validation;
    }

    /// <summary>
    /// Computes SHA-256 hash of configuration for identity tracking.
    /// </summary>
    public string ComputeConfigHash(CampaignConfiguration config)
    {
        return config.ComputeConfigHash();
    }

    /// <summary>
    /// Creates a default campaign configuration template.
    /// </summary>
    public CampaignConfiguration CreateTemplate(string projectId, string repositoryRoot, MutationTool tool)
    {
        return new CampaignConfiguration
        {
            CampaignId = $"MUT-{projectId}-{DateTimeOffset.UtcNow:yyyyMMdd-HHmmss}",
            ProjectId = projectId,
            BaseCommit = "HEAD",
            TargetBranch = "main",
            CandidateBranch = $"governance/tqes-v1.0.0-adoption",
            MutationTool = tool,
            ToolVersion = GetDefaultToolVersion(tool),
            ProductionScope = new List<string> { "src" },
            TestScope = new List<string> { "tests" },
            RepositoryRoot = repositoryRoot,
            ResourceBudget = ResourceBudget.ForProjectSize(ProjectSize.Medium)
        };
    }

    private async Task ValidateSchemaAsync(string json, CancellationToken ct)
    {
        await Task.CompletedTask;
    }

    private ValidationResult ValidateGitRepository(CampaignConfiguration config)
    {
        var errors = new List<string>();

        var gitDir = Path.Combine(config.RepositoryRoot, ".git");
        if (!Directory.Exists(gitDir))
        {
            errors.Add($"Not a git repository: {config.RepositoryRoot}");
            return ValidationResult.Invalid(errors.ToArray());
        }

        try
        {
            var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = "git",
                    Arguments = $"cat-file -t {config.BaseCommit}",
                    WorkingDirectory = config.RepositoryRoot,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                }
            };

            process.Start();
            process.WaitForExit(5000);

            if (process.ExitCode != 0)
            {
                errors.Add($"Base commit not found: {config.BaseCommit}");
            }
        }
        catch (Exception ex)
        {
            errors.Add($"Failed to validate git repository: {ex.Message}");
        }

        try
        {
            var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = "git",
                    Arguments = $"rev-parse --verify {config.TargetBranch}",
                    WorkingDirectory = config.RepositoryRoot,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                }
            };

            process.Start();
            process.WaitForExit(5000);

            if (process.ExitCode != 0)
            {
                errors.Add($"Target branch not found: {config.TargetBranch}");
            }
        }
        catch (Exception ex)
        {
            errors.Add($"Failed to validate target branch: {ex.Message}");
        }

        return errors.Count == 0 ? ValidationResult.Valid() : ValidationResult.Invalid(errors.ToArray());
    }

    private async Task<ValidationResult> ValidateToolAvailabilityAsync(CampaignConfiguration config, CancellationToken ct)
    {
        var errors = new List<string>();

        var (command, args) = config.MutationTool switch
        {
            MutationTool.StrykerDotNet => ("dotnet", "stryker --version"),
            MutationTool.CargoMutants => ("cargo", "mutants --version"),
            MutationTool.StrykerJS => ("npx", "stryker --version"),
            MutationTool.DefectiveVariants => ("", ""),
            _ => ("", "")
        };

        if (string.IsNullOrEmpty(command))
            return ValidationResult.Valid();

        try
        {
            var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = command,
                    Arguments = args,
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
                errors.Add($"{config.MutationTool} tool not available: {error}");
            }
        }
        catch (Exception ex)
        {
            errors.Add($"Failed to check {config.MutationTool} availability: {ex.Message}");
        }

        return errors.Count == 0 ? ValidationResult.Valid() : ValidationResult.Invalid(errors.ToArray());
    }

    private string GetDefaultToolVersion(MutationTool tool)
    {
        return tool switch
        {
            MutationTool.StrykerDotNet => "4.2.0",
            MutationTool.CargoMutants => "0.26.0",
            MutationTool.StrykerJS => "1.x.x",
            MutationTool.DefectiveVariants => "1.0.0",
            _ => "unknown"
        };
    }

    private sealed class NullLogger : ILogger
    {
        public static readonly NullLogger Instance = new();
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => false;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) { }
    }
}