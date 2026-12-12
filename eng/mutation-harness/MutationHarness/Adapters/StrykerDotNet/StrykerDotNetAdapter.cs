using System.Diagnostics;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using MutationHarness.Adapters;

namespace MutationHarness.Adapters.StrykerDotNet;

/// <summary>
/// Stryker.NET mutation testing adapter.
/// Executes `dotnet stryker` via local tool manifest.
/// </summary>
public sealed class StrykerDotNetAdapter : IMutationAdapter
{
    private readonly ILogger _logger;

    public string ToolId => "Stryker.NET";

    public StrykerDotNetAdapter(ILogger? logger = null)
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
                    FileName = "dotnet",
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
                Tool = "Stryker.NET",
                Version = version,
                ReleaseDate = DateTimeOffset.UtcNow
            };
        }
        catch (Exception ex)
        {
            _logger.LogWarning("Failed to get Stryker.NET version: {Error}", ex.Message);
            return new ToolVersion
            {
                Tool = "Stryker.NET",
                Version = "unknown",
                ReleaseDate = DateTimeOffset.UtcNow
            };
        }
    }

    /// <inheritdoc />
    public async Task<ValidationResult> ValidateConfigurationAsync(object config, CancellationToken ct = default)
    {
        if (config is not StrykerConfiguration strykerConfig)
            return ValidationResult.Invalid("Configuration must be StrykerConfiguration");

        return await Task.FromResult(strykerConfig.Validate());
    }

    /// <inheritdoc />
    public IEnumerable<string> GetSupportedOperators()
    {
        return new[]
        {
            "ArithmeticOperator", "LogicalOperator", "ComparisonOperator",
            "StringLiteral", "NullCheck", "ConditionalOperator",
            "AssignmentOperator", "UnaryOperator", "StatementDeletion",
            "BlockStatementDeletion", "MethodReturnValue",
            "ConstructorReturnValue", "ParameterValue", "LocalVariableValue",
            "FieldValue", "PropertyValue", "EventValue", "DelegateValue"
        };
    }

    /// <inheritdoc />
    public async Task<MutationResult> ExecuteAsync(object config, CancellationToken ct = default)
    {
        if (config is not StrykerConfiguration strykerConfig)
            throw new ArgumentException("Configuration must be StrykerConfiguration", nameof(config));

        var validation = await ValidateConfigurationAsync(strykerConfig, ct);
        if (!validation.IsValid)
            throw new InvalidOperationException($"Invalid Stryker configuration: {string.Join(", ", validation.Errors)}");

        await EnsureStrykerToolInstalledAsync(strykerConfig.WorkingDirectory, ct);

        var args = BuildStrykerArguments(strykerConfig);

        _logger.LogInformation("Executing Stryker.NET: dotnet stryker {Args}", args);

        var processResult = await ExecuteDotnetStrykerAsync(strykerConfig, args, ct);

        var artifacts = CollectArtifacts(strykerConfig);

        var rawJson = ExtractJsonReport(artifacts);
        StrykerDotNetResult? parsedResult = null;
        if (rawJson.HasValue)
        {
            parsedResult = StrykerDotNetResult.FromJsonReport(rawJson.Value, (await GetVersionAsync(ct)).Version);
        }

        var result = new StrykerDotNetResult
        {
            Tool = "Stryker.NET",
            ToolVersion = (await GetVersionAsync(ct)).Version,
            RawOutput = processResult.StandardOutput,
            RawError = processResult.StandardError,
            ExitCode = processResult.ExitCode,
            Artifacts = artifacts,
            RawJson = rawJson,
            TotalMutants = parsedResult?.TotalMutants ?? 0,
            Killed = parsedResult?.Killed ?? 0,
            Survived = parsedResult?.Survived ?? 0,
            Timeout = parsedResult?.Timeout ?? 0,
            NoCoverage = parsedResult?.NoCoverage ?? 0,
            CompileError = parsedResult?.CompileError ?? 0,
            RuntimeError = parsedResult?.RuntimeError ?? 0,
            Excluded = parsedResult?.Excluded ?? 0,
            Cancelled = parsedResult?.Cancelled ?? 0,
            MutationScore = parsedResult?.MutationScore ?? 0
        };

        result.EvidenceHashes = await ComputeEvidenceHashesAsync(artifacts, ct);

        return result;
    }

    private async Task EnsureStrykerToolInstalledAsync(string workingDirectory, CancellationToken ct)
    {
        var toolsManifest = Path.Combine(workingDirectory, ".config", "dotnet-tools.json");
        if (!File.Exists(toolsManifest))
        {
            _logger.LogWarning("No .config/dotnet-tools.json found at {Path}. Stryker.NET may not be pinned.", toolsManifest);
            return;
        }

        var restoreProcess = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = "dotnet",
                Arguments = "tool restore",
                WorkingDirectory = workingDirectory,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            }
        };

        restoreProcess.Start();
        await restoreProcess.WaitForExitAsync(ct);

        if (restoreProcess.ExitCode != 0)
        {
            var error = await restoreProcess.StandardError.ReadToEndAsync(ct);
            _logger.LogWarning("dotnet tool restore failed: {Error}", error);
        }
    }

    /// <summary>
    /// Builds the Stryker.NET invocation.
    ///
    /// DEFECT FIX (native qualification, Phase B): the previous implementation
    /// emitted CLI switches that Stryker.NET 4.2.0 does not accept
    /// (--output, --excluded-mutations, --log-level, --max-concurrent-test-runners,
    /// --timeout-ms, --diagnostics). A native campaign could therefore never have
    /// started. Settings are now carried in a generated config file using the
    /// engine's allowed key set, and the CLI invocation is reduced to the config
    /// file plus the genuinely supported switches.
    /// </summary>
    private string BuildStrykerArguments(StrykerConfiguration config)
    {
        var args = new List<string> { "stryker" };

        if (!string.IsNullOrWhiteSpace(config.ConfigFilePath))
        {
            // Portable path contract (Phase B): engine-facing paths are normalized to the
            // platform-native separator so Windows and Linux behave identically. The predecessor
            // passed POSIX separators straight through, which aborted the Linux native campaign
            // with "System.FormatException: Commandline could not be parsed".
            var nativeConfig = MutationHarness.NativeQualification.PathContract
                .ToNativeSeparators(config.ConfigFilePath);
            args.Add($"--config-file \"{nativeConfig}\"");
        }

        if (!string.IsNullOrWhiteSpace(config.MutationLevel) && config.MutationLevel != "standard")
        {
            args.Add($"--mutation-level {config.MutationLevel}");
        }

        if (config.Reporters.Count > 0)
        {
            args.Add($"--reporter {string.Join(" ", config.Reporters)}");
        }

        if (config.BreakOnInitialTestFailure)
            args.Add("--break-on-initial-test-failure");

        if (config.Baseline)
            args.Add("--baseline");

        if (!string.IsNullOrWhiteSpace(config.Since))
            args.Add($"--since {config.Since}");

        return string.Join(" ", args);
    }

    private async Task<ProcessResult> ExecuteDotnetStrykerAsync(StrykerConfiguration config, string arguments, CancellationToken ct)
    {
        var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = "dotnet",
                Arguments = arguments,
                WorkingDirectory = config.WorkingDirectory,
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

    private MutationArtifacts CollectArtifacts(StrykerConfiguration config)
    {
        var outputDir = Path.Combine(config.WorkingDirectory, config.OutputDirectory);
        var artifacts = new MutationArtifacts();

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

        artifacts.CheckpointPath = Path.Combine(config.WorkingDirectory, "stryker-checkpoint.json");
        artifacts.TestResultsPath = FindFile(config.WorkingDirectory, "test-results.trx") ?? string.Empty;
        artifacts.CoverageReportPath = FindFile(config.WorkingDirectory, "coverage.cobertura.xml") ?? string.Empty;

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

    private sealed class NullLogger : ILogger<StrykerDotNetAdapter>
    {
        public static readonly NullLogger Instance = new();
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => false;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) { }
    }
}