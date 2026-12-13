using System.Diagnostics;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using MutationHarness.Adapters;

namespace MutationHarness.Adapters.CargoMutants;

/// <summary>
/// cargo-mutants mutation testing adapter for Rust.
/// Executes `cargo mutants` command.
/// </summary>
public sealed class CargoMutantsAdapter : IMutationAdapter
{
    private readonly ILogger _logger;

    public string ToolId => "cargo-mutants";

    public CargoMutantsAdapter(ILogger? logger = null)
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
                    FileName = "cargo",
                    Arguments = "mutants --version",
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
                Tool = "cargo-mutants",
                Version = version,
                ReleaseDate = DateTimeOffset.UtcNow
            };
        }
        catch (Exception ex)
        {
            _logger.LogWarning("Failed to get cargo-mutants version: {Error}", ex.Message);
            return new ToolVersion
            {
                Tool = "cargo-mutants",
                Version = "unknown",
                ReleaseDate = DateTimeOffset.UtcNow
            };
        }
    }

    /// <inheritdoc />
    public async Task<ValidationResult> ValidateConfigurationAsync(object config, CancellationToken ct = default)
    {
        if (config is not CargoMutantsConfiguration cargoConfig)
            return ValidationResult.Invalid("Configuration must be CargoMutantsConfiguration");

        return await Task.FromResult(cargoConfig.Validate());
    }

    /// <inheritdoc />
    public IEnumerable<string> GetSupportedOperators()
    {
        return new[]
        {
            "arithmetic", "logic", "comparison", "negation",
            "constant", "return", "unary", "binary"
        };
    }

    /// <inheritdoc />
    public async Task<MutationResult> ExecuteAsync(object config, CancellationToken ct = default)
    {
        if (config is not CargoMutantsConfiguration cargoConfig)
            throw new ArgumentException("Configuration must be CargoMutantsConfiguration", nameof(config));

        var validation = await ValidateConfigurationAsync(cargoConfig, ct);
        if (!validation.IsValid)
            throw new InvalidOperationException($"Invalid cargo-mutants configuration: {string.Join(", ", validation.Errors)}");

        await EnsureCargoMutantsInstalledAsync(ct);

        var args = BuildCargoMutantsArguments(cargoConfig);

        _logger.LogInformation("Executing cargo-mutants: cargo mutants {Args}", args);

        var processResult = await ExecuteCargoMutantsAsync(cargoConfig, args, ct);

        var artifacts = CollectArtifacts(cargoConfig);

        var rawJson = ExtractJsonReport(artifacts);
        CargoMutantsResult? parsedResult = null;
        if (rawJson.HasValue)
        {
            parsedResult = CargoMutantsResult.FromJsonReport(rawJson.Value, (await GetVersionAsync(ct)).Version);
        }

        var result = new CargoMutantsResult
        {
            Tool = "cargo-mutants",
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
            BuildFailure = parsedResult?.BuildFailure ?? 0,
            TestError = parsedResult?.TestError ?? 0,
            Skipped = parsedResult?.Skipped ?? 0,
            MutationScore = parsedResult?.MutationScore ?? 0
        };

        result.EvidenceHashes = await ComputeEvidenceHashesAsync(artifacts, ct);

        return result;
    }

    private async Task EnsureCargoMutantsInstalledAsync(CancellationToken ct)
    {
        var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = "cargo",
                Arguments = "install cargo-mutants --locked --version 0.26.0",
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
            _logger.LogWarning("cargo-mutants install failed (may already be installed): {Error}", error);
        }
    }

    private string BuildCargoMutantsArguments(CargoMutantsConfiguration config)
    {
        var args = new List<string> { "mutants" };

        if (config.Crates.Any())
        {
            foreach (var crate in config.Crates)
            {
                args.Add($"--crate {crate}");
            }
        }

        foreach (var excludeCrate in config.ExcludeCrates)
        {
            args.Add($"--exclude-crate {excludeCrate}");
        }

        if (config.Mutators.Any())
        {
            args.Add($"--mutators {string.Join(",", config.Mutators)}");
        }

        args.Add($"--timeout {config.TimeoutSeconds}");
        args.Add($"--jobs {config.Jobs}");

        if (!string.IsNullOrWhiteSpace(config.Target))
        {
            args.Add($"--target {config.Target}");
        }

        foreach (var cargoArg in config.CargoArgs)
        {
            args.Add(cargoArg);
        }

        args.Add($"--output-format {config.OutputFormat}");
        args.Add($"--output-file {config.OutputFile}");

        if (!string.IsNullOrWhiteSpace(config.BaselineFile))
        {
            args.Add($"--baseline-file {config.BaselineFile}");
        }

        if (config.MaxMutantsPerFunction > 0)
        {
            args.Add($"--max-mutants-per-function {config.MaxMutantsPerFunction}");
        }

        if (config.IgnoreIgnoredTests)
        {
            args.Add("--ignore-ignored-tests");
        }

        if (config.Release)
        {
            args.Add("--release");
        }

        return string.Join(" ", args);
    }

    private async Task<ProcessResult> ExecuteCargoMutantsAsync(CargoMutantsConfiguration config, string arguments, CancellationToken ct)
    {
        var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = "cargo",
                Arguments = arguments,
                WorkingDirectory = config.WorkspaceRoot,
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

    private MutationArtifacts CollectArtifacts(CargoMutantsConfiguration config)
    {
        var artifacts = new MutationArtifacts();

        var outputPath = Path.Combine(config.WorkspaceRoot, config.OutputFile);
        if (File.Exists(outputPath))
        {
            artifacts.RawReportPath = outputPath;
        }

        var htmlPath = Path.ChangeExtension(outputPath, ".html");
        if (File.Exists(htmlPath))
        {
            artifacts.HtmlReportPath = htmlPath;
        }

        if (!string.IsNullOrWhiteSpace(config.BaselineFile))
        {
            artifacts.CheckpointPath = Path.Combine(config.WorkspaceRoot, config.BaselineFile);
        }

        artifacts.TestResultsPath = FindFile(config.WorkspaceRoot, "test-results.xml") ?? string.Empty;
        artifacts.CoverageReportPath = FindFile(config.WorkspaceRoot, "cobertura.xml") ?? string.Empty;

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

    private sealed class NullLogger : ILogger<CargoMutantsAdapter>
    {
        public static readonly NullLogger Instance = new();
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => false;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) { }
    }
}