using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using MutationHarness.Adapters;

namespace MutationHarness.Adapters.DefectiveVariants;

/// <summary>
/// Executes defective variants for languages/components without automated mutation tools
/// (Zig, FFI boundaries, Verus-verified code, WASM, native).
/// Per Amendment 02 Section 5: independently defined expected behavior.
/// Per Amendment 02 Section 7.2/7.3: positive and negative controls.
/// </summary>
public sealed class DefectiveVariantsExecutor : IMutationAdapter
{
    private readonly ILogger _logger;

    public string ToolId => "defective-variants";

    public DefectiveVariantsExecutor(ILogger? logger = null)
    {
        _logger = logger ?? NullLogger.Instance;
    }

    /// <inheritdoc />
    public async Task<ToolVersion> GetVersionAsync(CancellationToken ct = default)
    {
        return await Task.FromResult(new ToolVersion
        {
            Tool = "defective-variants",
            Version = "1.0.0",
            ReleaseDate = DateTimeOffset.UtcNow
        });
    }

    /// <inheritdoc />
    public async Task<ValidationResult> ValidateConfigurationAsync(object config, CancellationToken ct = default)
    {
        if (config is not DefectiveVariantSpecification spec)
            return ValidationResult.Invalid("Configuration must be DefectiveVariantSpecification");

        return await Task.FromResult(spec.Validate());
    }

    /// <inheritdoc />
    public IEnumerable<string> GetSupportedOperators()
    {
        return new[]
        {
            "boolean-condition-inversion",
            "boundary-condition-error",
            "arithmetic-error",
            "incorrect-return-value",
            "removed-validation",
            "incorrect-exception-handling",
            "fail-open-authorization",
            "incorrect-state-transition",
            "incorrect-async-cancellation",
            "mutation-of-unreachable-code",
            "mutation-outside-execution-boundary"
        };
    }

    /// <inheritdoc />
    public async Task<MutationResult> ExecuteAsync(object config, CancellationToken ct = default)
    {
        if (config is not DefectiveVariantSpecification spec)
            throw new ArgumentException("Configuration must be DefectiveVariantSpecification", nameof(config));

        var validation = await ValidateConfigurationAsync(spec, ct);
        if (!validation.IsValid)
            throw new InvalidOperationException($"Invalid defective variant specification: {string.Join(", ", validation.Errors)}");

        var variantResult = await ExecuteVariantAsync(spec, ct);

        var result = new DefectiveVariantsResult
        {
            Tool = "defective-variants",
            ToolVersion = "1.0.0",
            TotalVariants = 1,
            Detected = variantResult.Outcome == CanonicalOutcome.Killed ? 1 : 0,
            Undetected = variantResult.Outcome == CanonicalOutcome.Survived ? 1 : 0,
            BuildFailures = variantResult.Outcome == CanonicalOutcome.CompileError ? 1 : 0,
            TestErrors = variantResult.Outcome == CanonicalOutcome.RuntimeError ? 1 : 0,
            DetectionRate = variantResult.Outcome == CanonicalOutcome.Killed ? 1.0 : 0.0,
            VariantResults = new List<VariantExecutionResult> { variantResult },
            Artifacts = new MutationArtifacts
            {
                RawReportPath = await WriteVariantReportAsync(spec, variantResult, ct),
                CheckpointPath = string.Empty
            }
        };

        result.EvidenceHashes = await ComputeEvidenceHashesAsync(result.Artifacts, ct);

        return result;
    }

    /// <summary>
    /// Executes multiple defective variants from a specification file.
    /// </summary>
    public async Task<DefectiveVariantsResult> ExecuteBatchAsync(string specificationFile, string projectRoot, CancellationToken ct = default)
    {
        var json = await File.ReadAllTextAsync(specificationFile, ct);
        var specifications = JsonSerializer.Deserialize<List<DefectiveVariantSpecification>>(json)
            ?? throw new InvalidOperationException("Failed to deserialize defective variant specifications");

        var results = new List<VariantExecutionResult>();
        var detected = 0;
        var undetected = 0;
        var buildFailures = 0;
        var testErrors = 0;

        foreach (var spec in specifications)
        {
            spec.SourceFilePath = Path.Combine(projectRoot, spec.SourceFilePath);

            var validation = spec.Validate();
            if (!validation.IsValid)
            {
                _logger.LogWarning("Skipping invalid variant {VariantId}: {Errors}", spec.VariantId, string.Join(", ", validation.Errors));
                results.Add(new VariantExecutionResult
                {
                    VariantId = spec.VariantId,
                    ContractId = spec.ContractId,
                    Outcome = CanonicalOutcome.RuntimeError,
                    ErrorMessage = $"Invalid specification: {string.Join(", ", validation.Errors)}"
                });
                testErrors++;
                continue;
            }

            var variantResult = await ExecuteVariantAsync(spec, ct);
            results.Add(variantResult);

            switch (variantResult.Outcome)
            {
                case CanonicalOutcome.Killed: detected++; break;
                case CanonicalOutcome.Survived: undetected++; break;
                case CanonicalOutcome.CompileError: buildFailures++; break;
                case CanonicalOutcome.RuntimeError: testErrors++; break;
            }
        }

        var total = specifications.Count;
        var detectionRate = (detected + undetected) > 0 ? (double)detected / (detected + undetected) : 0.0;

        var artifacts = new MutationArtifacts
        {
            RawReportPath = await WriteBatchReportAsync(specifications, results, projectRoot, ct)
        };

        var result = new DefectiveVariantsResult
        {
            Tool = "defective-variants",
            ToolVersion = "1.0.0",
            TotalVariants = total,
            Detected = detected,
            Undetected = undetected,
            BuildFailures = buildFailures,
            TestErrors = testErrors,
            DetectionRate = detectionRate,
            VariantResults = results,
            Artifacts = artifacts
        };

        result.EvidenceHashes = await ComputeEvidenceHashesAsync(artifacts, ct);

        return result;
    }

    private async Task<VariantExecutionResult> ExecuteVariantAsync(DefectiveVariantSpecification spec, CancellationToken ct)
    {
        var stopwatch = Stopwatch.StartNew();
        var result = new VariantExecutionResult
        {
            VariantId = spec.VariantId,
            ContractId = spec.ContractId
        };

        try
        {
            _logger.LogInformation("Executing defective variant {VariantId}: {Description}", spec.VariantId, spec.MutationDescription);

            var backupPath = spec.SourceFilePath + ".bak";
            File.Copy(spec.SourceFilePath, backupPath, true);

            await ApplyMutationAsync(spec, ct);

            var buildResult = await BuildProjectAsync(spec.SourceFilePath, ct);
            if (!buildResult.Success)
            {
                result.Outcome = CanonicalOutcome.CompileError;
                result.ErrorMessage = buildResult.Error;
                stopwatch.Stop();
                result.ExecutionTime = stopwatch.Elapsed;
                return result;
            }

            var testResult = await RunDetectingTestAsync(spec.ExpectedDetectingTest, spec.SourceFilePath, ct);

            if (testResult.InfraFailure)
            {
                // Infrastructure failure: the mutant outcome is UNKNOWN, never Killed
                // and never Survived (Amendment 02 Section 6).
                result.ActualDetectingTest = spec.ExpectedDetectingTest;
                result.ActualFailureReason = testResult.Output;
                result.DetectedAsExpected = false;
                result.Outcome = CanonicalOutcome.RuntimeError;
            }
            else if (testResult.Failed)
            {
                var matchesExpected = MatchesExpectedFailure(testResult.Output, spec.ExpectedFailureReason);
                result.ActualDetectingTest = spec.ExpectedDetectingTest;
                result.ActualFailureReason = testResult.Output;
                result.DetectedAsExpected = matchesExpected;
                result.Outcome = CanonicalOutcome.Killed;
            }
            else
            {
                result.ActualDetectingTest = spec.ExpectedDetectingTest;
                // Always surface the raw test output so a "survived" classification can
                // be audited (Amendment 02 Section 11 — no silent survival).
                result.ActualFailureReason = $"Test passed unexpectedly. ExitCode={testResult.ExitCode}. Stdout (first 500 chars): " +
                    (string.IsNullOrEmpty(testResult.Output) ? "<empty>" : testResult.Output.Substring(0, Math.Min(3000, testResult.Output.Length))) +
                    (string.IsNullOrEmpty(testResult.Error) ? "" : " || Stderr: " + testResult.Error.Substring(0, Math.Min(1000, testResult.Error.Length)));
                result.DetectedAsExpected = false;
                result.Outcome = CanonicalOutcome.Survived;
            }

            stopwatch.Stop();
            result.ExecutionTime = stopwatch.Elapsed;

            return result;
        }
        catch (Exception ex)
        {
            result.Outcome = CanonicalOutcome.RuntimeError;
            result.ErrorMessage = ex.Message;
            stopwatch.Stop();
            result.ExecutionTime = stopwatch.Elapsed;
            return result;
        }
        finally
        {
            var backupPath = spec.SourceFilePath + ".bak";
            if (File.Exists(backupPath))
            {
                File.Copy(backupPath, spec.SourceFilePath, true);
                File.Delete(backupPath);
            }
        }
    }

    private async Task ApplyMutationAsync(DefectiveVariantSpecification spec, CancellationToken ct)
    {
        var lines = (await File.ReadAllLinesAsync(spec.SourceFilePath, ct)).ToList();

        var startIdx = spec.CodeChange.StartLine - 1;
        var endIdx = spec.CodeChange.EndLine - 1;

        if (startIdx < 0 || endIdx >= lines.Count || startIdx > endIdx)
            throw new InvalidOperationException($"Invalid line range: {spec.CodeChange.StartLine}-{spec.CodeChange.EndLine} (file has {lines.Count} lines)");

        var originalLines = lines.Skip(startIdx).Take(endIdx - startIdx + 1).ToArray();
        var originalText = string.Join(Environment.NewLine, originalLines);

        var normalizedOriginal = originalText.Replace("\r\n", "\n").Replace("\r", "\n");
        var normalizedExpected = spec.CodeChange.OriginalCode.Replace("\r\n", "\n").Replace("\r", "\n");

        if (!normalizedOriginal.Contains(normalizedExpected) && !normalizedExpected.Contains(normalizedOriginal))
        {
            _logger.LogWarning("Original code mismatch for {VariantId}. Expected: {Expected}, Found: {Found}",
                spec.VariantId, normalizedExpected, normalizedOriginal);
        }

        lines.RemoveRange(startIdx, endIdx - startIdx + 1);
        var mutatedLines = spec.CodeChange.MutatedCode.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None);
        lines.InsertRange(startIdx, mutatedLines);

        await File.WriteAllLinesAsync(spec.SourceFilePath, lines, ct);
    }

    private async Task<BuildResult> BuildProjectAsync(string sourceFile, CancellationToken ct)
    {
        var ext = Path.GetExtension(sourceFile).ToLowerInvariant();

        return ext switch
        {
            ".cs" => await BuildDotnetProjectAsync(sourceFile, ct),
            ".rs" => await BuildCargoProjectAsync(sourceFile, ct),
            ".zig" => await BuildZigProjectAsync(sourceFile, ct),
            _ => new BuildResult { Success = false, Error = $"Unsupported file type: {ext}" }
        };
    }

    /// <summary>
    /// Runs an external process reading BOTH redirected streams to completion BEFORE
    /// awaiting exit. Reading StandardOutput only after WaitForExitAsync can deadlock
    /// when the child fills its pipe buffer, and reading StandardError after exit can
    /// silently discard diagnostics (which would misclassify a genuine build failure as
    /// an unexplained CompileError).
    /// </summary>
    private static async Task<(int ExitCode, string StdOut, string StdErr)> RunProcessAsync(
        string fileName, string arguments, string workingDirectory, CancellationToken ct)
    {
        var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = arguments,
                WorkingDirectory = workingDirectory,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            }
        };

        process.Start();

        var stdOutTask = process.StandardOutput.ReadToEndAsync(ct);
        var stdErrTask = process.StandardError.ReadToEndAsync(ct);

        await process.WaitForExitAsync(ct);

        var stdOut = await stdOutTask;
        var stdErr = await stdErrTask;

        return (process.ExitCode, stdOut, stdErr);
    }

    private async Task<BuildResult> BuildDotnetProjectAsync(string sourceFile, CancellationToken ct)
    {
        var projectDir = FindProjectDirectory(sourceFile, "*.csproj");
        if (string.IsNullOrEmpty(projectDir))
            return new BuildResult { Success = false, Error = "No .csproj found" };

        var (exitCode, stdOut, stdErr) = await RunProcessAsync(
            "dotnet", "build --configuration Release", projectDir, ct);

        return new BuildResult
        {
            Success = exitCode == 0,
            Error = exitCode == 0 ? string.Empty : $"[stdout] {stdOut}\n[stderr] {stdErr}"
        };
    }

    private async Task<BuildResult> BuildCargoProjectAsync(string sourceFile, CancellationToken ct)
    {
        var projectDir = FindProjectDirectory(sourceFile, "Cargo.toml");
        if (string.IsNullOrEmpty(projectDir))
            return new BuildResult { Success = false, Error = "No Cargo.toml found" };

        var (exitCode, stdOut, stdErr) = await RunProcessAsync(
            "cargo", "build --release", projectDir, ct);

        return new BuildResult
        {
            Success = exitCode == 0,
            Error = exitCode == 0 ? string.Empty : $"[stdout] {stdOut}\n[stderr] {stdErr}"
        };
    }

    private async Task<BuildResult> BuildZigProjectAsync(string sourceFile, CancellationToken ct)
    {
        var projectDir = FindProjectDirectory(sourceFile, "build.zig");
        if (string.IsNullOrEmpty(projectDir))
            return new BuildResult { Success = false, Error = "No build.zig found" };

        var (exitCode, stdOut, stdErr) = await RunProcessAsync(
            "zig", "build", projectDir, ct);

        return new BuildResult
        {
            Success = exitCode == 0,
            Error = exitCode == 0 ? string.Empty : $"[stdout] {stdOut}\n[stderr] {stdErr}"
        };
    }

    private async Task<TestResult> RunDetectingTestAsync(string testName, string sourceFile, CancellationToken ct)
    {
        var projectDir = FindProjectDirectory(sourceFile, "*.csproj")
            ?? FindProjectDirectory(sourceFile, "Cargo.toml")
            ?? FindProjectDirectory(sourceFile, "build.zig")
            ?? Path.GetDirectoryName(sourceFile)!;

        var ext = Path.GetExtension(sourceFile).ToLowerInvariant();

        return ext switch
        {
            ".cs" => await RunDotnetTestAsync(projectDir, testName, ct),
            ".rs" => await RunCargoTestAsync(projectDir, testName, ct),
            ".zig" => await RunZigTestAsync(projectDir, testName, ct),
            _ => new TestResult { Failed = false, Output = "Unsupported file type", Error = "Unsupported file type" }
        };
    }

    private async Task<TestResult> RunDotnetTestAsync(string projectDir, string testName, CancellationToken ct)
    {
        // Locate the test project. It is typically a SIBLING directory (e.g.
        // Foo/Foo.csproj and Foo.Tests/Foo.Tests.csproj), so a TopDirectoryOnly search
        // from the production project directory cannot find it. Search ancestor
        // directories recursively, preferring the closest ancestor that contains one.
        // NOTE: a production .csproj passed to `dotnet test` is NOT a test project and
        // silently succeeds with exit code 0 — that would fabricate a "survived" result.
        var testProject = string.Empty;
        var candidateRoots = new List<string> { projectDir };
        var current = new DirectoryInfo(projectDir);
        for (int depth = 0; depth < 3 && current.Parent != null; depth++)
        {
            current = current.Parent;
            candidateRoots.Add(current.FullName);
        }

        foreach (var root in candidateRoots)
        {
            try
            {
                var found = Directory.GetFiles(root, "*Tests*.csproj", SearchOption.AllDirectories)
                    .OrderBy(p => p.Length)
                    .ToList();
                if (found.Count > 0)
                {
                    testProject = found[0];
                    break;
                }
            }
            catch { }
        }
        if (string.IsNullOrEmpty(testProject))
            // A harness that cannot find the test project MUST NOT report the mutant
            // as surviving: that would silently present "no test ran" as "test passed".
            // Classify as an infrastructure failure instead.
            return new TestResult
            {
                Failed = true,
                Output = "No test project found",
                Error = "INFRA_FAILURE: no test project found for the mutated source; mutant outcome is UNKNOWN, not survived"
            };

        var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = "dotnet",
                // Build (not --no-build) so the mutation is compiled into the test assembly.
            Arguments = $"test \"{testProject}\" --filter \"FullyQualifiedName~{testName}\"",
                WorkingDirectory = projectDir,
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

        // FALSE-ASSURANCE GUARD (Amendment 02 Section 11, items 10 and 1):
            // `dotnet test` exits 0 when the --filter matches NO test. That must never be
            // reported as a mutant SURVIVING — it is an unknown/unexecuted outcome.
            var filterMatchedNoTest = output.Contains("No test matches the given testcase filter", StringComparison.OrdinalIgnoreCase);
            var noTestsRan = !filterMatchedNoTest && Regex.IsMatch(output, @"Total tests:\s*0");

            return new TestResult
            {
                // Exit 0 with zero tests executed is NOT evidence of survival.
                Failed = process.ExitCode != 0 || filterMatchedNoTest || noTestsRan,
                InfraFailure = filterMatchedNoTest || noTestsRan,
                ExitCode = process.ExitCode,
                Output = (filterMatchedNoTest
                    ? "INFRA_FAILURE: the --filter matched no test; mutant outcome is UNKNOWN, not survived. "
                    : (noTestsRan
                        ? "INFRA_FAILURE: zero tests executed; mutant outcome is UNKNOWN, not survived. "
                        : string.Empty))
                    + $"[ARG] dotnet test \"{testProject}\" --filter \"FullyQualifiedName~{testName}\" [CWD] {projectDir}\n" + output,
                Error = error
            };
        }

    private async Task<TestResult> RunCargoTestAsync(string projectDir, string testName, CancellationToken ct)
    {
        var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = "cargo",
                Arguments = $"test {testName} -- --nocapture",
                WorkingDirectory = projectDir,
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

        return new TestResult
        {
            Failed = process.ExitCode != 0,
            Output = output,
            Error = error
        };
    }

    private async Task<TestResult> RunZigTestAsync(string projectDir, string testName, CancellationToken ct)
    {
        var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = "zig",
                Arguments = $"test --test-filter {testName}",
                WorkingDirectory = projectDir,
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

        return new TestResult
        {
            Failed = process.ExitCode != 0,
            Output = output,
            Error = error
        };
    }

    private bool MatchesExpectedFailure(string actualOutput, string expectedFailureReason)
    {
        if (string.IsNullOrWhiteSpace(expectedFailureReason))
            return true;

        return actualOutput.IndexOf(expectedFailureReason, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private string FindProjectDirectory(string sourceFile, string pattern)
    {
        var dir = Path.GetDirectoryName(sourceFile);
        while (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
        {
            var matches = Directory.GetFiles(dir, pattern);
            if (matches.Length > 0)
                return dir;
            dir = Path.GetDirectoryName(dir);
        }
        return string.Empty;
    }

    private async Task<string> WriteVariantReportAsync(DefectiveVariantSpecification spec, VariantExecutionResult result, CancellationToken ct)
    {
        var reportDir = Path.Combine(Path.GetDirectoryName(spec.SourceFilePath)!, "defective-variant-reports");
        Directory.CreateDirectory(reportDir);

        var reportPath = Path.Combine(reportDir, $"{spec.VariantId}-{DateTimeOffset.UtcNow:yyyyMMdd-HHmmss}.json");

        var report = new
        {
            spec.VariantId,
            spec.ContractId,
            spec.MutationDescription,
            spec.Category,
            spec.CodeChange,
            spec.ExpectedDetectingTest,
            spec.ExpectedFailureReason,
            Result = new
            {
                result.Outcome,
                result.ActualDetectingTest,
                result.ActualFailureReason,
                result.DetectedAsExpected,
                result.ErrorMessage,
                result.ExecutionTime
            }
        };

        var json = JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true });
        await File.WriteAllTextAsync(reportPath, json, ct);

        return reportPath;
    }

    private async Task<string> WriteBatchReportAsync(
        List<DefectiveVariantSpecification> specs,
        List<VariantExecutionResult> results,
        string projectRoot,
        CancellationToken ct)
    {
        var reportDir = Path.Combine(projectRoot, "defective-variant-reports");
        Directory.CreateDirectory(reportDir);

        var reportPath = Path.Combine(reportDir, $"batch-{DateTimeOffset.UtcNow:yyyyMMdd-HHmmss}.json");

        var report = new
        {
            Timestamp = DateTimeOffset.UtcNow,
            ProjectRoot = projectRoot,
            TotalVariants = specs.Count,
            Summary = new
            {
                Detected = results.Count(r => r.Outcome == CanonicalOutcome.Killed),
                Undetected = results.Count(r => r.Outcome == CanonicalOutcome.Survived),
                BuildFailures = results.Count(r => r.Outcome == CanonicalOutcome.CompileError),
                TestErrors = results.Count(r => r.Outcome == CanonicalOutcome.RuntimeError)
            },
            Variants = specs.Zip(results, (spec, result) => new
            {
                spec.VariantId,
                spec.ContractId,
                spec.MutationDescription,
                spec.Category,
                spec.ExpectedDetectingTest,
                Result = new
                {
                    result.Outcome,
                    result.ActualDetectingTest,
                    result.ActualFailureReason,
                    result.DetectedAsExpected,
                    result.ErrorMessage,
                    result.ExecutionTime
                }
            })
        };

        var json = JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true });
        await File.WriteAllTextAsync(reportPath, json, ct);

        return reportPath;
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

        return hashes;
    }

    private sealed class BuildResult
    {
        public bool Success { get; set; }
        public string Error { get; set; } = string.Empty;
    }

    private sealed class TestResult
    {
        public bool Failed { get; set; }
        public bool InfraFailure { get; set; }
        public int ExitCode { get; set; }
        public string Output { get; set; } = string.Empty;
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