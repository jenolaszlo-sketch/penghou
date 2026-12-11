using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using MutationHarness.Adapters;

namespace MutationHarness.Adapters.StrykerJS;

/// <summary>
/// Stryker-JS mutation testing adapter for TypeScript/JavaScript.
/// Executes `npx stryker run` command.
/// </summary>
public sealed class StrykerJSAdapter : IMutationAdapter
{
    private readonly ILogger _logger;

    public string ToolId => "Stryker-JS";

    public StrykerJSAdapter(ILogger? logger = null)
    {
        _logger = logger ?? NullLogger.Instance;
    }

    /// <inheritdoc />
    public async Task<ToolVersion> GetVersionAsync(CancellationToken ct = default)
    {
        try
        {
            var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = "npx",
                    Arguments = "stryker --version",
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                }
            };

            process.Start();
            var output = await process.StandardOutput.ReadToEndAsync(ct);
            await process.WaitForExitAsync(ct);

            var version = output.Trim();
            if (string.IsNullOrWhiteSpace(version))
                version = "unknown";

            return new ToolVersion
            {
                Tool = "Stryker-JS",
                Version = version,
                ReleaseDate = DateTimeOffset.UtcNow
            };
        }
        catch (Exception ex)
        {
            _logger.LogWarning("Failed to get Stryker-JS version: {Error}", ex.Message);
            return new ToolVersion
            {
                Tool = "Stryker-JS",
                Version = "unknown",
                ReleaseDate = DateTimeOffset.UtcNow
            };
        }
    }

    /// <inheritdoc />
    public async Task<ValidationResult> ValidateConfigurationAsync(object config, CancellationToken ct = default)
    {
        if (config is not StrykerJSConfiguration strykerConfig)
            return ValidationResult.Invalid("Configuration must be StrykerJSConfiguration");

        return await Task.FromResult(strykerConfig.Validate());
    }

    /// <inheritdoc />
    public IEnumerable<string> GetSupportedOperators()
    {
        return new[]
        {
            "ArithmeticOperator", "LogicalOperator", "ComparisonOperator",
            "StringLiteral", "NullCheck", "ConditionalOperator",
            "AssignmentOperator", "UnaryOperator", "BlockStatement",
            "CatchClause", "EmptyStatement", "SpreadOperator"
        };
    }

    /// <inheritdoc />
    public async Task<MutationResult> ExecuteAsync(object config, CancellationToken ct = default)
    {
        if (config is not StrykerJSConfiguration strykerConfig)
            throw new ArgumentException("Configuration must be StrykerJSConfiguration", nameof(config));

        var validation = await ValidateConfigurationAsync(strykerConfig, ct);
        if (!validation.IsValid)
            throw new InvalidOperationException($"Invalid Stryker-JS configuration: {string.Join(", ", validation.Errors)}");

        await EnsureDependenciesInstalledAsync(strykerConfig.ProjectRoot, ct);

        var configPath = await WriteConfigFileAsync(strykerConfig, ct);

        var args = BuildStrykerArguments(configPath);

        _logger.LogInformation("Executing Stryker-JS: npx stryker run {Args}", args);

        var processResult = await ExecuteStrykerAsync(strykerConfig.ProjectRoot, args, ct);

        var artifacts = CollectArtifacts(strykerConfig.ProjectRoot);

        var rawJson = ExtractJsonReport(artifacts);
        StrykerJSResult? parsedResult = null;
        if (rawJson.HasValue)
        {
            parsedResult = StrykerJSResult.FromJsonReport(rawJson.Value, (await GetVersionAsync(ct)).Version);
        }

        var result = new StrykerJSResult
        {
            Tool = "Stryker-JS",
            ToolVersion = (await GetVersionAsync(ct)).Version,
            RawOutput = processResult.StandardOutput,
            RawError = processResult.StandardError,
            ExitCode = processResult.ExitCode,
            Artifacts = artifacts,
            RawJson = rawJson,
            TotalMutants = parsedResult?.TotalMutants ?? 0,
            Killed = parsedResult?.Killed ?? 0,
            Survived = parsedResult?.Survived ?? 0,
            TimedOut = parsedResult?.TimedOut ?? 0,
            NoCoverage = parsedResult?.NoCoverage ?? 0,
            CompileError = parsedResult?.CompileError ?? 0,
            RuntimeError = parsedResult?.RuntimeError ?? 0,
            Ignored = parsedResult?.Ignored ?? 0,
            MutationScore = parsedResult?.MutationScore ?? 0
        };

        result.EvidenceHashes = await ComputeEvidenceHashesAsync(artifacts, ct);

        return result;
    }

    private async Task EnsureDependenciesInstalledAsync(string projectRoot, CancellationToken ct)
    {
        var packageJson = Path.Combine(projectRoot, "package.json");
        if (!File.Exists(packageJson))
        {
            _logger.LogWarning("No package.json found at {Path}. Stryker-JS dependencies may not be installed.", packageJson);
            return;
        }

        var nodeModules = Path.Combine(projectRoot, "node_modules");
        if (!Directory.Exists(nodeModules))
        {
            var installProcess = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = "pnpm",
                    Arguments = "install",
                    WorkingDirectory = projectRoot,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                }
            };

            installProcess.Start();
            await installProcess.WaitForExitAsync(ct);

            if (installProcess.ExitCode != 0)
            {
                var error = await installProcess.StandardError.ReadToEndAsync(ct);
                _logger.LogWarning("pnpm install failed: {Error}", error);
            }
        }
    }

    private async Task<string> WriteConfigFileAsync(StrykerJSConfiguration config, CancellationToken ct)
    {
        var configPath = Path.Combine(config.ProjectRoot, "stryker.conf.json");

        var jsonConfig = new Dictionary<string, object?>
        {
            ["$schema"] = "https://stryker-mutator.io/schema/stryker-schema.json",
            ["mutate"] = config.MutatePatterns,
            ["testRunner"] = config.TestRunner,
            ["reporters"] = config.Reporters,
            ["coverageAnalysis"] = config.CoverageAnalysis,
            ["thresholds"] = new Dictionary<string, object>
            {
                ["high"] = config.Thresholds.High,
                ["low"] = config.Thresholds.Low,
                ["break"] = config.Thresholds.Break
            },
            ["mutator"] = new Dictionary<string, object>
            {
                ["excludedMutations"] = config.Mutator.ExcludedMutations
            },
            ["concurrency"] = config.Concurrency,
            ["timeoutMs"] = config.TimeoutMs,
            ["maxConcurrentTestRunners"] = config.MaxConcurrentTestRunners,
            ["breakOnInitialTestFailure"] = config.BreakOnInitialTestFailure,
            ["since"] = config.Since,
            ["logLevel"] = config.LogLevel
        };

        var json = JsonSerializer.Serialize(jsonConfig, new JsonSerializerOptions
        {
            WriteIndented = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        });

        await File.WriteAllTextAsync(configPath, json, ct);
        return configPath;
    }

    private string BuildStrykerArguments(string configPath)
    {
        return $"run --config-file \"{configPath}\"";
    }

    private async Task<ProcessResult> ExecuteStrykerAsync(string workingDirectory, string arguments, CancellationToken ct)
    {
        var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = "npx",
                Arguments = arguments,
                WorkingDirectory = workingDirectory,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            }
        };

        process.Start();

        var outputTask = process.StandardOutput.ReadToEndAsync(ct);
        var errorTask = process.StandardError.ReadToEndAsync(ct);

        await process.WaitForExitAsync(ct);

        var output = await outputTask;
        var error = await errorTask;

        return new ProcessResult
        {
            ExitCode = process.ExitCode,
            StandardOutput = output,
            StandardError = error
        };
    }

    private MutationArtifacts CollectArtifacts(string projectRoot)
    {
        var artifacts = new MutationArtifacts();

        var outputDir = Path.Combine(projectRoot, "reports", "mutation");
        if (Directory.Exists(outputDir))
        {
            var reportDirs = Directory.GetDirectories(outputDir)
                .OrderByDescending(d => Directory.GetCreationTime(d))
                .ToArray();

            if (reportDirs.Length > 0)
            {
                var latestDir = reportDirs[0];
                artifacts.RawReportPath = FindFile(latestDir, "mutation-report.json") ?? string.Empty;
                artifacts.HtmlReportPath = FindFile(latestDir, "mutation-report.html") ?? string.Empty;
                artifacts.MarkdownReportPath = FindFile(latestDir, "mutation-report.md") ?? string.Empty;
            }
        }

        artifacts.CheckpointPath = Path.Combine(projectRoot, ".stryker-checkpoint.json");
        artifacts.TestResultsPath = FindFile(projectRoot, "test-results.xml") ?? string.Empty;
        artifacts.CoverageReportPath = FindFile(projectRoot, "cobertura.xml") ?? string.Empty;

        return artifacts;
    }

    private JsonElement? ExtractJsonReport(MutationArtifacts artifacts)
    {
        if (!string.IsNullOrWhiteSpace(artifacts.RawReportPath) && File.Exists(artifacts.RawReportPath))
        {
            try
            {
                var json = File.ReadAllText(artifacts.RawReportPath);
                return JsonDocument.Parse(json).RootElement.Clone();
            }
            catch
            {
            }
        }
        return null;
    }

    private async Task<EvidenceHashes> ComputeEvidenceHashesAsync(MutationArtifacts artifacts, CancellationToken ct)
    {
        var hashes = new EvidenceHashes();

        async Task<string?> HashFile(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
                return null;

            using var stream = File.OpenRead(path);
            using var sha256 = System.Security.Cryptography.SHA256.Create();
            var hash = await sha256.ComputeHashAsync(stream, ct);
            return Convert.ToHexString(hash).ToLowerInvariant();
        }

        hashes.RawReportSha256 = await HashFile(artifacts.RawReportPath) ?? string.Empty;
        hashes.TestResultsSha256 = await HashFile(artifacts.TestResultsPath) ?? string.Empty;
        hashes.CoverageReportSha256 = await HashFile(artifacts.CoverageReportPath) ?? string.Empty;

        return hashes;
    }

    private static string? FindFile(string directory, string pattern)
    {
        try
        {
            var files = Directory.GetFiles(directory, pattern, SearchOption.AllDirectories);
            return files.Length > 0 ? files[0] : null;
        }
        catch
        {
            return null;
        }
    }

    private sealed class ProcessResult
    {
        public int ExitCode { get; set; }
        public string StandardOutput { get; set; } = string.Empty;
        public string StandardError { get; set; } = string.Empty;
    }

    private sealed class NullLogger : ILogger<StrykerJSAdapter>
    {
        public static readonly NullLogger Instance = new();
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => false;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) { }
    }
}