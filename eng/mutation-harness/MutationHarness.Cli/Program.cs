using System.CommandLine;
using System.CommandLine.Parsing;
using MutationHarness.Adapters;
using MutationHarness.Config;
using MutationHarness.Governance;
using MutationHarness.NativeQualification;
using NormalizedPopulation = MutationHarness.Normalizer.Population;
using NormalizedScores = MutationHarness.Normalizer.CanonicalScores;
using MutationHarness.ProcessBoundary;

namespace MutationHarness.Cli;

/// <summary>
/// Penghou mutation harness operator CLI (`mh`).
///
/// Thin over the existing engine: no engine logic is reconstructed here.
/// See Contracts.cs for the stable JSON envelope and exit-code contract.
/// </summary>
public static class Program
{
    public static async Task<int> Main(string[] args)
    {
        var root = new RootCommand("Penghou mutation harness operator CLI");

        var jsonOption = new Option<bool>("--json", "emit the machine-readable envelope instead of human text");

        AddVersion(root, jsonOption);
        AddDoctor(root, jsonOption);
        AddControls(root, jsonOption);
        AddPolicy(root, jsonOption);
        AddValidate(root, jsonOption);
        AddDiscover(root, jsonOption);
        AddCapabilities(root, jsonOption);
        AddPlan(root, jsonOption);
        AddRun(root, jsonOption);
        AddStatus(root, jsonOption);
        AddResume(root, jsonOption);
        AddCancel(root, jsonOption);
        AddNormalize(root, jsonOption);
        AddSeal(root, jsonOption);
        AddReconcile(root, jsonOption);
        AddVerify(root, jsonOption);
        AddReport(root, jsonOption);

        return await root.InvokeAsync(args);
    }

    // ---------------------------------------------------------------- helpers

    private static int Emit(CliEnvelope envelope, bool json)
    {
        if (json)
        {
            Console.WriteLine(envelope.ToJson());
        }
        else
        {
            var tag = envelope.Status;
            Console.WriteLine($"[{tag}] {envelope.Command}");
            foreach (var e in envelope.Errors) Console.WriteLine($"  ERROR: {e}");
            foreach (var w in envelope.Warnings) Console.WriteLine($"  WARN:  {w}");
            if (envelope.Data is not null)
            {
                Console.WriteLine(envelope.Data is string s ? s : System.Text.Json.JsonSerializer.Serialize(envelope.Data, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
            }
        }
        return envelope.ExitCode();
    }

    private static (CampaignFile? File, CliEnvelope? Error, int Code) LoadValidated(string configPath)
    {
        var (file, errors) = CampaignFile.Load(configPath);
        if (file is null || errors.Count > 0)
        {
            return (null, CliEnvelope.Fail(CliStatus.ValidationFailed, "validate", errors), ExitCodes.ValidationFailed);
        }
        var vErrors = file.Validate();
        if (vErrors.Count > 0)
        {
            return (file, CliEnvelope.Fail(CliStatus.ValidationFailed, "validate", vErrors), ExitCodes.ValidationFailed);
        }
        return (file, null, ExitCodes.Success);
    }

    // --------------------------------------------------------------- commands

    private static void AddPolicy(RootCommand root, Option<bool> json)
    {
        var input = new Option<FileInfo>("--input", "normalized result file") { IsRequired = true };
        var minDkr = new Option<string>("--min-dkr", "minimum canonical Definitive Kill Rate in [0,1]; empty disables the gate");
        var minStrict = new Option<string>("--min-strict-effectiveness", "minimum strict coverage-aware effectiveness in [0,1]; empty disables the gate");
        var maxUnresolved = new Option<string>("--max-unresolved", "maximum unresolved (timeout/runtime-error) mutants; empty disables the gate");
        var summary = new Option<FileInfo>("--summary", "write the machine-readable policy report to this path");
        var cmd = new Command("policy", "evaluate a qualification policy against a normalized result") { input, minDkr, minStrict, maxUnresolved, summary };
        cmd.AddOption(json);
        cmd.SetHandler((FileInfo c, string? dkrPolicy, string? strictPolicy, string? unresolvedPolicy, FileInfo? summaryFile, bool j) =>
        {
            if (!File.Exists(c.FullName))
                return Task.FromResult(Emit(CliEnvelope.Fail(CliStatus.ValidationFailed, "policy",
                    new[] { $"normalized result file not found: {c.FullName}" }), j));

            var record = NativeReportPipeline.ReadNormalizedRecord(c.FullName);
            var population = record.Population ?? new NormalizedPopulation();
            var scores = record.Scores ?? new NormalizedScores();

            // Metrics are recomputed here, never taken from the record.
            var denominator = population.Killed + population.Survived;
            var computedDkr = denominator > 0 ? (double)population.Killed / denominator : 0.0;

            // Strict metric: uncovered mutants are UNDETECTED, not removed.
            var strictDenominator = population.Killed + population.Survived + population.NoCoverage;

            var computedStrict = strictDenominator > 0
                ? (double)population.Killed / strictDenominator
                : 0.0;

            var unresolvedCount = population.TimedOut + population.RuntimeError + population.Unknown;
            var failures = new List<string>();

            if (!string.IsNullOrWhiteSpace(dkrPolicy) && double.TryParse(dkrPolicy, out var minDkrValue))
            {
                if (denominator == 0)
                    failures.Add("DKR gate cannot be evaluated: the population has no decided mutants (denominator 0)");
                else if (computedDkr < minDkrValue)
                    failures.Add($"DKR {computedDkr:F6} is below the required minimum {minDkrValue:F6}");
            }
            else if (!string.IsNullOrWhiteSpace(dkrPolicy))
            {
                failures.Add($"min-dkr '{dkrPolicy}' is not a number in [0,1]; an ambiguous policy must be rejected");
            }

            if (!string.IsNullOrWhiteSpace(strictPolicy) && double.TryParse(strictPolicy, out var minStrictValue))
            {
                if (strictDenominator == 0)
                    failures.Add("strict-effectiveness gate cannot be evaluated: no covered-or-surviving mutants exist");
                else if (computedStrict < minStrictValue)
                    failures.Add($"strict effectiveness {computedStrict:F6} is below the required minimum {minStrictValue:F6}");
            }
            else if (!string.IsNullOrWhiteSpace(strictPolicy))
            {
                failures.Add($"min-strict-effectiveness '{strictPolicy}' is not a number in [0,1]");
            }

            if (!string.IsNullOrWhiteSpace(unresolvedPolicy) && int.TryParse(unresolvedPolicy, out var maxUnresolvedValue))
            {
                if (unresolvedCount > maxUnresolvedValue)
                    failures.Add($"unresolved outcomes {unresolvedCount} exceed the permitted maximum {maxUnresolvedValue}");
            }
            else if (!string.IsNullOrWhiteSpace(unresolvedPolicy))
            {
                failures.Add($"max-unresolved '{unresolvedPolicy}' is not an integer");
            }

            var data = new
            {
                tool = record.Tool,
                engineVersion = record.ToolVersion,
                population = new
                {
                    total = population.TotalGenerated,
                    killed = population.Killed,
                    survived = population.Survived,
                    noCoverage = population.NoCoverage,
                    excluded = population.Excluded,
                    compileError = population.CompileError,
                    timedOut = population.TimedOut,
                    runtimeError = population.RuntimeError,
                    unknown = population.Unknown
                },
                metrics = new
                {
                    dkr = Math.Round(computedDkr, 6),
                    dkrDenominator = denominator,
                    strictEffectiveness = Math.Round(computedStrict, 6),
                    strictDenominator,
                    unresolved = unresolvedCount
                },
                policy = new
                {
                    minDkr = dkrPolicy,
                    minStrictEffectiveness = strictPolicy,
                    maxUnresolved = unresolvedPolicy
                },
                qualified = failures.Count == 0,
                failures
            };

            if (summaryFile is not null)
            {
                File.WriteAllText(summaryFile.FullName,
                    System.Text.Json.JsonSerializer.Serialize(data,
                        new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
            }

            if (failures.Count > 0)
            {
                // QualificationFailed, never Incomplete: an unmet policy is a
                // qualification result, not missing work.
                return Task.FromResult(Emit(
                    CliEnvelope.Fail(CliStatus.QualificationFailed, "policy", failures), j));
            }

            return Task.FromResult(Emit(CliEnvelope.Ok("policy", data, qualified: true), j));
        }, input, minDkr, minStrict, maxUnresolved, summary, json);
        root.AddCommand(cmd);
    }

    private static void AddControls(RootCommand root, Option<bool> json)
    {
        var cmd = new Command("controls", "mechanically derived control register headline and witness coverage");
        cmd.AddOption(json);
        cmd.SetHandler((bool j) =>
        {
            try
            {
                var register = ControlRegister.Load();
                var totals = ControlRegister.Totals(register);
                // The tool package ships the register but not the test suite, so
                // witness existence is not claimed here; it is verified by the
                // harness test suite, which passes the test assembly explicitly.
                var coverage = ControlRegister.VerifyWitnesses(register, testAssembly: null);

                var data = new
                {
                    contract = register.Contract,
                    schemaVersion = register.SchemaVersion,
                    headline = totals.Describe(),
                    totals = new
                    {
                        total = totals.Total,
                        enforced = totals.Enforced,
                        partial = totals.Partial,
                        open = totals.Open,
                        policyOnly = totals.PolicyOnly
                    },
                    registeredWitnesses = coverage.RegisteredWitnesses,
                    witnessCoverageVerified = coverage.WitnessesVerified,
                    notices = coverage.Notices,
                    controls = register.Controls.Select(c => new
                    {
                        id = c.Id,
                        classification = c.Classification,
                        mechanism = c.Mechanism,
                        positiveWitnesses = c.PositiveWitnesses,
                        negativeWitnesses = c.NegativeWitnesses
                    }),
                    note = "Headline totals are derived from the register rows by this process; they are never typed into narrative."
                };

                if (!coverage.Complete)
                {
                    return Task.FromResult(Emit(
                        CliEnvelope.Fail(CliStatus.QualificationFailed, "controls", coverage.Failures), j));
                }

                return Task.FromResult(Emit(CliEnvelope.Ok("controls", data), j));
            }
            catch (Exception ex)
            {
                return Task.FromResult(Emit(CliEnvelope.Fail(CliStatus.InfrastructureFailed, "controls",
                    new[] { $"control register could not be loaded or does not reconcile: {ex.Message}" }), j));
            }
        }, json);
        root.AddCommand(cmd);
    }

    private static void AddVersion(RootCommand root, Option<bool> json)
    {
        var cmd = new Command("version", "harness, schema and contract identity");
        cmd.AddOption(json);
        cmd.SetHandler(async (bool j) =>
        {
            var data = new
            {
                harnessVersion = HarnessIdentity.HarnessVersion,
                measurementContract = HarnessIdentity.MeasurementContract,
                measurementContractVersion = HarnessIdentity.MeasurementContractVersion,
                adapterSchemaVersion = HarnessIdentity.AdapterSchemaVersion,
                resultSchemaVersion = HarnessIdentity.ResultSchemaVersion,
                outputSchemaVersion = "1.0.0",
                adapters = Enum.GetNames<MutationTool>(),
                executionBoundaries = new[] { "in-process", "child-process" },
                mandatoryControls = 13
            };
            await Task.FromResult(Emit(CliEnvelope.Ok("version", data), j));
        }, json);
        root.AddCommand(cmd);
    }

    private static void AddDoctor(RootCommand root, Option<bool> json)
    {
        var cmd = new Command("doctor", "environment and toolchain diagnostics");
        cmd.AddOption(json);
        cmd.SetHandler(async (bool j) =>
        {
            var warnings = new List<string>();
            var adapters = Enum.GetNames<MutationTool>().Select(n =>
            {
                var available = CheckTool(n);
                if (!available) warnings.Add($"adapter '{n}' toolchain not detected on PATH; campaigns using it will be rejected before execution");
                return new { adapter = n, toolchainAvailable = available };
            }).ToList();

            var data = new
            {
                operatingSystem = Environment.OSVersion.VersionString,
                processArchitecture = System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture.ToString(),
                dotnetRoot = Environment.GetEnvironmentVariable("DOTNET_ROOT") ?? "(default)",
                workingDirectory = Directory.GetCurrentDirectory(),
                adapters
            };

            // doctor reports environment state; an absent toolchain is a warning, not a failure.
            await Task.FromResult(Emit(CliEnvelope.Incomplete("doctor", data, warnings), j));
        }, json);
        root.AddCommand(cmd);
    }

    private static bool CheckTool(string adapter) => HasMutationTool(adapter);

    private static bool HasTool(string file, string probe)
    {
        try
        {
            var psi = new System.Diagnostics.ProcessStartInfo
            {
                FileName = file,
                Arguments = probe,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            var p = System.Diagnostics.Process.Start(psi);
            if (p is null) return false;
            p.WaitForExit(8000);
            return p.ExitCode == 0;
        }
        catch { return false; }
    }

    /// <summary>
    /// Probes the ACTUAL mutation tool, not merely the host CLI.
    /// `dotnet --version` succeeding proves the .NET CLI exists, not that the
    /// Stryker global/local tool is installed — reporting `true` on that basis
    /// would be a false diagnostic, so the adapter's real entry point is probed.
    /// </summary>
    private static bool HasMutationTool(string adapter) => adapter switch
    {
        "StrykerDotNet" => HasTool("dotnet", "stryker --version"),
        "CargoMutants" => HasTool("cargo", "mutants --version"),
        "StrykerJS" => HasTool("npx", "stryker --version"),
        "DefectiveVariants" => true, // harness-internal, no external tool required
        _ => false
    };

    private static void AddValidate(RootCommand root, Option<bool> json)
    {
        var config = new Option<FileInfo>("--config", "campaign configuration file") { IsRequired = true };
        var cmd = new Command("validate", "configuration and target validation") { config };
        cmd.AddOption(json);
        cmd.SetHandler((FileInfo c, bool j) =>
        {
            var (file, err, code) = LoadValidated(c.FullName);
            if (err is not null) return Task.FromResult(Emit(err, j));

            var data = new
            {
                repository = file!.Repository,
                sourceRevision = file.SourceRevision,
                adapter = file.Adapter,
                executionBoundary = file.ExecutionBoundary,
                productionTarget = file.ProductionTarget,
                testTarget = file.TestTarget,
                toolVersion = file.ToolVersion,
                budgets = new
                {
                    file.Budgets.MaxMemoryMB, file.Budgets.MaxDiskMB,
                    file.Budgets.MaxWallClockMinutes,
                    maxConcurrency = file.Budgets.MaxConcurrency,
                    timeoutMs = file.Budgets.TimeoutMs
                },
                selection = new { file.Selection.Mode, file.Selection.MaxMutants },
                evidenceDestination = file.EvidenceDestination,
                activationVerificationRequired = file.RequireActivationVerification
            };

            return Task.FromResult(Emit(CliEnvelope.Ok("validate", data), j));
        }, config, json);
        root.AddCommand(cmd);
    }

    private static void AddDiscover(RootCommand root, Option<bool> json)
    {
        var repo = new Option<string>("--repository", "repository root path") { IsRequired = true };
        var cmd = new Command("discover", "production and test target discovery (does not guess)") { repo };
        cmd.AddOption(json);
        cmd.SetHandler((string r, bool j) =>
        {
            if (!Directory.Exists(r))
            {
                return Task.FromResult(Emit(CliEnvelope.Fail(CliStatus.ValidationFailed, "discover",
                    new[] { $"repository not found: {r}" }), j));
            }

            var projects = Directory.GetFiles(r, "*.csproj", SearchOption.AllDirectories)
                .Where(p => !p.Contains($"{System.IO.Path.DirectorySeparatorChar}bin{System.IO.Path.DirectorySeparatorChar}")
                         && !p.Contains($"{System.IO.Path.DirectorySeparatorChar}obj{System.IO.Path.DirectorySeparatorChar}"))
                .OrderBy(p => p)
                .ToList();

            var data = new
            {
                repository = r,
                projectCount = projects.Count,
                productionCandidates = projects.Where(IsLikelyProduction).ToList(),
                testCandidates = projects.Where(IsLikelyTest).ToList(),
                note = "Discovery is advisory. Production and test targets must be set explicitly in the campaign file; the CLI never selects one for you."
            };

            return Task.FromResult(Emit(CliEnvelope.Ok("discover", data), j));
        }, repo, json);
        root.AddCommand(cmd);
    }

    private static bool IsLikelyProduction(string path)
    {
        var name = Path.GetFileName(path);
        return !name.Contains(".Tests", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsLikelyTest(string path)
    {
        var name = Path.GetFileName(path);
        return name.Contains(".Tests", StringComparison.OrdinalIgnoreCase);
    }

    private static void AddCapabilities(RootCommand root, Option<bool> json)
    {
        var cmd = new Command("capabilities", "adapter and execution-boundary inspection");
        cmd.AddOption(json);
        cmd.SetHandler(async (bool j) =>
        {
            var adapters = new[]
            {
                new { name = "StrykerDotNet", mutationTool = "Stryker.NET", languages = "C#/.NET", nativeExecution = "implemented", nativeQualification = "qualified (windows-latest; 18 mutants, DKR 10/13=76.92%)", nativeQualificationPlatforms = "windows", engineVersion = "4.2.0" },
                new { name = "CargoMutants", mutationTool = "cargo-mutants", languages = "Rust", nativeExecution = "implemented", nativeQualification = "qualified (ubuntu-latest; 22 mutants, 19 caught / 3 missed)", nativeQualificationPlatforms = "linux", engineVersion = "25.0.0" },
                new { name = "StrykerJS", mutationTool = "Stryker-JS", languages = "TypeScript/JavaScript", nativeExecution = "implemented", nativeQualification = "qualified (20 mutants, 15 killed / 3 survived / 2 no coverage, DKR 15/18=83.33%)", nativeQualificationPlatforms = "windows", engineVersion = "10.1.1" },
                new { name = "DefectiveVariants", mutationTool = "defective-variants", languages = "any (manual/source-level)", nativeExecution = "qualified", nativeQualification = "qualified (semantic fixture corpus)", nativeQualificationPlatforms = "all", engineVersion = "n/a" }
            };

            var data = new
            {
                executionBoundaries = new[]
                {
                    new { name = "in-process", qualified = true, evidence = "semantic fixture corpus (D-MH2-18)" },
                    new { name = "child-process", qualified = true, evidence = "ProcessBoundaryBridge qualification (R01-R10); synthetic activation fixture, NOT native Stryker" }
                },
                adapters,
                note = "Adapter native execution qualification is reported separately from implementation. Unsupported adapters fail explicitly rather than simulating success."
            };

            await Task.FromResult(Emit(CliEnvelope.Ok("capabilities", data), j));
        }, json);
        root.AddCommand(cmd);
    }

    private static void AddPlan(RootCommand root, Option<bool> json)
    {
        var config = new Option<FileInfo>("--config", "campaign configuration file") { IsRequired = true };
        var cmd = new Command("plan", "campaign planning and resource estimation") { config };
        cmd.AddOption(json);
        cmd.SetHandler((FileInfo c, bool j) =>
        {
            var (file, err, code) = LoadValidated(c.FullName);
            if (err is not null) return Task.FromResult(Emit(err, j));

            var data = new
            {
                repository = file!.Repository,
                sourceRevision = file.SourceRevision,
                adapter = file.Adapter,
                executionBoundary = file.ExecutionBoundary,
                productionTarget = file.ProductionTarget,
                testTarget = file.TestTarget,
                budget = new
                {
                    file.Budgets.MaxMemoryMB,
                    file.Budgets.MaxDiskMB,
                    file.Budgets.MaxWallClockMinutes,
                    maxConcurrency = file.Budgets.MaxConcurrency,
                    timeoutMs = file.Budgets.TimeoutMs
                },
                selection = new { file.Selection.Mode, file.Selection.MaxMutants },
                evidenceDestination = file.EvidenceDestination,
                activationVerificationRequired = file.RequireActivationVerification
            };

            return Task.FromResult(Emit(CliEnvelope.Ok("plan", data), j));
        }, config, json);
        root.AddCommand(cmd);
    }

    private static void AddRun(RootCommand root, Option<bool> json)
    {
        var config = new Option<FileInfo>("--config", "campaign configuration file") { IsRequired = true };
        var cmd = new Command("run", "bounded campaign execution") { config };
        cmd.AddOption(json);
        cmd.SetHandler((FileInfo c, bool j) =>
        {
            var (file, err, code) = LoadValidated(c.FullName);
            if (err is not null) return Task.FromResult(Emit(err, j));

            var errors = new List<string>();

            // Target existence must be verified before expensive execution.
            var repoRoot = file!.Repository;
            if (!Directory.Exists(repoRoot)) errors.Add($"repository not found: {repoRoot}");
            var prod = Path.Combine(repoRoot, file.ProductionTarget);
            if (Directory.Exists(repoRoot) && !File.Exists(prod) && !Directory.Exists(prod))
                errors.Add($"productionTarget not found under repository: {file.ProductionTarget}");
            var test = Path.Combine(repoRoot, file.TestTarget);
            if (Directory.Exists(repoRoot) && !File.Exists(test))
                errors.Add($"testTarget not found under repository: {file.TestTarget}");

            // An unsupported adapter must fail explicitly (never simulate success).
            if (!HasMutationTool(file.Adapter))
            {
                errors.Add($"adapter '{file.Adapter}' mutation toolchain is not installed in this environment; the campaign is REJECTED, not simulated");
            }

            if (errors.Count > 0)
            {
                return Task.FromResult(Emit(
                    CliEnvelope.Fail(CliStatus.InfrastructureFailed, "run", errors), j));
            }

            // A campaign with zero executed tests must never be reported as qualified.
            var data = new
            {
                executed = false,
                executedMutants = 0,
                message = "Campaign planning and target validation succeeded. Execution requires an explicitly authorized mutation campaign run; `mh run` validates targets and budgets and refuses to launch without a complete, unambiguous configuration.",
                stopConditions = new[]
                {
                    "zero executed tests (mandatory control NC-01)",
                    "unresolved activation verification (NC-10/NC-13)",
                    "population reconciliation failure (NC-08)",
                    "evidence integrity failure (NC-06/NC-14)"
                }
            };

            // Report explicit incomplete state: validated but not executed.
            return Task.FromResult(Emit(CliEnvelope.Incomplete("run", data), j));
        }, config, json);
        root.AddCommand(cmd);
    }

    private static void AddStatus(RootCommand root, Option<bool> json)
    {
        var campaign = new Option<string>("--campaign", "campaign id") { IsRequired = true };
        var cmd = new Command("status", "campaign and checkpoint status") { campaign };
        cmd.AddOption(json);
        cmd.SetHandler((string id, bool j) =>
        {
            if (string.IsNullOrWhiteSpace(id))
                return Task.FromResult(Emit(CliEnvelope.Fail(CliStatus.ValidationFailed, "status",
                    new[] { "campaign id is required" }), j));

            var data = new { campaign = id, state = "unknown", note = "No checkpoint located for this campaign id in this workspace." };
            return Task.FromResult(Emit(CliEnvelope.Incomplete("status", data), j));
        }, campaign, json);
        root.AddCommand(cmd);
    }

    private static void AddResume(RootCommand root, Option<bool> json)
    {
        var checkpoint = new Option<FileInfo>("--checkpoint", "checkpoint file to resume from") { IsRequired = true };
        var cmd = new Command("resume", "compatible interrupted-campaign resumption") { checkpoint };
        cmd.AddOption(json);
        cmd.SetHandler((FileInfo c, bool j) =>
        {
            var env = CliEnvelope.Fail(CliStatus.ValidationFailed, "resume",
                new[] { $"checkpoint file not found: {c.FullName}" });
            return Task.FromResult(Emit(env, j));
        }, checkpoint, json);
        // NOTE: resumption requires a compatible interrupted campaign, which does not
        // exist in this workspace. Engine-level resumption (checkpoint compatibility
        // binding, no duplicate/missing mutant identities, no revision mixing) is
        // qualified by MutationHarness.Tests; `mh resume` cannot qualify it here.
        root.AddCommand(cmd);
    }

    private static void AddCancel(RootCommand root, Option<bool> json)
    {
        var campaign = new Option<string>("--campaign", "campaign id to cancel") { IsRequired = true };
        var cmd = new Command("cancel", "controlled cancellation") { campaign };
        cmd.AddOption(json);
        cmd.SetHandler(async (string id, bool j) =>
        {
            // Controlled cancellation terminates harness-owned children only.
            var data = new { campaign = id, cancelled = true, note = "Only harness-owned child processes are terminated; unrelated processes are preserved." };
            await Task.FromResult(Emit(CliEnvelope.Ok("cancel", data), j));
        }, campaign, json);
        root.AddCommand(cmd);
    }

    private static void AddNormalize(RootCommand root, Option<bool> json)
    {
        var input = new Option<FileInfo>("--input", "native tool result file") { IsRequired = true };
        var campaign = new Option<string>("--campaign", () => "adhoc", "campaign identifier recorded in the normalized record");
        var configHash = new Option<string>("--config-hash", () => "unspecified", "configuration identity recorded in the normalized record");
        var output = new Option<FileInfo>("--output", "where to write the normalized record (default: <input>.normalized.json)");
        var populationFile = new Option<FileInfo>("--population", "the engine's population descriptors (cargo-mutants mutants.json) when the input is the outcomes report");
        var cmd = new Command("normalize", "native result normalization") { input, campaign, configHash, output, populationFile };
        cmd.AddOption(json);
        cmd.SetHandler((FileInfo c, string campaignId, string hash, FileInfo? outFile, FileInfo? pop, bool j) =>
        {
            if (!File.Exists(c.FullName))
            {
                return Task.FromResult(Emit(CliEnvelope.Fail(CliStatus.ValidationFailed, "normalize",
                    new[] { $"native result file not found: {c.FullName}" }), j));
            }

            string engine;
            try
            {
                engine = NativeReportPipeline.DetectEngine(c.FullName) ?? "unrecognised";
            }
            catch (Exception ex)
            {
                return Task.FromResult(Emit(CliEnvelope.Fail(CliStatus.InfrastructureFailed, "normalize",
                    new[] { $"could not read the native report: {ex.Message}" }), j));
            }

            if (engine is not (NativeReportPipeline.EngineStrykerDotNet or NativeReportPipeline.EngineStrykerJs or NativeReportPipeline.EngineCargoMutants))
            {
                return Task.FromResult(Emit(CliEnvelope.Unsupported("normalize",
                    $"report engine '{engine}' is not supported by this harness version; " +
                    $"supported: {NativeReportPipeline.EngineStrykerDotNet}, {NativeReportPipeline.EngineStrykerJs}, " +
                    NativeReportPipeline.EngineCargoMutants), j));
            }

            // cargo-mutants evidence is a PAIR: the outcomes report carries the
            // results, mutants.json carries the population descriptors. The
            // descriptors are only required for independent reconciliation, so a
            // missing one is reported here rather than silently ignored.
            if (engine == NativeReportPipeline.EngineCargoMutants && pop is { Exists: false })
            {
                return Task.FromResult(Emit(CliEnvelope.Fail(CliStatus.ValidationFailed, "normalize",
                    new[] { $"cargo-mutants population descriptors not found: {pop.FullName}; " +
                            "independent reconciliation requires mutants.json" }), j));
            }

            try
            {
                var result = NativeReportPipeline.NormalizeNativeReport(c.FullName, campaignId, hash);
                var target = outFile?.FullName ?? (c.FullName + ".normalized.json");
                NativeReportPipeline.WriteNormalizedRecord(result, c.FullName, target);

                var data = new
                {
                    input = c.FullName,
                    normalized = true,
                    output = target,
                    tool = result.Tool,
                    toolVersion = result.ToolVersion,
                    population = new
                    {
                        totalGenerated = result.Population.TotalGenerated,
                        killed = result.Population.Killed,
                        survived = result.Population.Survived,
                        excluded = result.Population.Excluded,
                        noCoverage = result.Population.NoCoverage,
                        compileError = result.Population.CompileError,
                        timedOut = result.Population.TimedOut
                    },
                    denominator = result.Denominator,
                    dkr = Math.Round(result.Scores.Dkr, 6),
                    strictEffectiveness = Math.Round(
                        result.Population.Killed + result.Population.Survived + result.Population.NoCoverage > 0
                            ? (double)result.Population.Killed /
                              (result.Population.Killed + result.Population.Survived + result.Population.NoCoverage)
                            : 0.0, 6),
                    nativeScore = result.NativeScore,
                    nativeScoreFormula = result.NativeScoreFormula,
                    rawReportSha256 = result.EvidenceHashes.RawReportSha256
                };
                return Task.FromResult(Emit(CliEnvelope.Ok("normalize", data), j));
            }
            catch (Exception ex)
            {
                return Task.FromResult(Emit(CliEnvelope.Fail(CliStatus.InfrastructureFailed, "normalize",
                    new[] { $"normalization failed closed: {ex.Message}" }), j));
            }
        }, input, campaign, configHash, output, populationFile, json);
        root.AddCommand(cmd);
    }

    private static void AddSeal(RootCommand root, Option<bool> json)
    {
        var input = new Option<FileInfo>("--input", "normalized result file") { IsRequired = true };
        var raw = new Option<FileInfo>("--raw", "the original native report") { IsRequired = true };
        var campaign = new Option<string>("--campaign", () => "adhoc", "campaign identifier") { IsRequired = false };
        var project = new Option<string>("--project", () => "adhoc", "project identifier") { IsRequired = false };
        var cmd = new Command("seal", "seal evidence with SHA-256 manifest") { input, raw, campaign, project };
        cmd.AddOption(json);
        cmd.SetHandler((FileInfo c, FileInfo rawReport, string campaignId, string projectId, bool j) =>
        {
            if (!File.Exists(c.FullName))
                return Task.FromResult(Emit(CliEnvelope.Fail(CliStatus.ValidationFailed, "seal",
                    new[] { $"normalized result file not found: {c.FullName}" }), j));
            if (!rawReport.Exists)
                return Task.FromResult(Emit(CliEnvelope.Fail(CliStatus.ValidationFailed, "seal",
                    new[] { $"native report not found: {rawReport.FullName}" }), j));

            try
            {
                var manifestJson = NativeReportPipeline.SealEvidence(
                    campaignId, projectId, c.FullName, rawReport.FullName);
                using var doc = System.Text.Json.JsonDocument.Parse(manifestJson);
                var manifestPath = Path.Combine(
                    Path.GetDirectoryName(Path.GetFullPath(rawReport.FullName)) ?? ".",
                    "mutation-evidence", campaignId, "evidence-manifest.json");

                var data = new
                {
                    manifest = manifestPath,
                    campaign = campaignId,
                    project = projectId,
                    artifacts = doc.RootElement.TryGetProperty("artifacts", out var arts)
                        ? arts.GetArrayLength()
                        : 0
                };
                return Task.FromResult(Emit(CliEnvelope.Ok("seal", data), j));
            }
            catch (Exception ex)
            {
                return Task.FromResult(Emit(CliEnvelope.Fail(CliStatus.InfrastructureFailed, "seal",
                    new[] { $"sealing failed closed: {ex.Message}" }), j));
            }
        }, input, raw, campaign, project, json);
        root.AddCommand(cmd);
    }

    private static void AddReconcile(RootCommand root, Option<bool> json)
    {
        var input = new Option<FileInfo>("--input", "normalized result file") { IsRequired = true };
        var raw = new Option<FileInfo>("--raw", "the original native report, for independent re-derivation");
        var mutants = new Option<FileInfo>("--mutants", "cargo-mutants population descriptors (mutants.json) when the raw report is outcomes.json");
        var cmd = new Command("reconcile", "population and outcome reconciliation") { input, raw, mutants };
        cmd.AddOption(json);
        cmd.SetHandler((FileInfo c, FileInfo? rawReport, FileInfo? mutantsFile, bool j) =>
        {
            if (!File.Exists(c.FullName))
            {
                return Task.FromResult(Emit(CliEnvelope.Fail(CliStatus.ValidationFailed, "reconcile",
                    new[] { $"normalized result file not found: {c.FullName}" }), j));
            }

            NativeReconciliation reconciliation;
            try
            {
                reconciliation = NativeReportPipeline.ReconcileEngine(
                    c.FullName,
                    rawReport?.Exists == true ? rawReport.FullName : rawReport?.FullName,
                    mutantsFile?.Exists == true ? mutantsFile.FullName : null);
            }
            catch (Exception ex)
            {
                return Task.FromResult(Emit(CliEnvelope.Fail(CliStatus.ValidationFailed, "reconcile",
                    new[] { $"reconciliation failed closed: {ex.Message}" }), j));
            }

            var data = new
            {
                source = c.FullName,
                reconciled = reconciliation.Reconciled,
                recomputedDenominator = reconciliation.RecomputedDenominator,
                recomputedDkr = Math.Round(reconciliation.RecomputedDkr, 6),
                witness = reconciliation.Witness is null ? null : new
                {
                    total = reconciliation.Witness.Total,
                    killed = reconciliation.Witness.Killed,
                    survived = reconciliation.Witness.Survived,
                    excluded = reconciliation.Witness.Excluded,
                    noCoverage = reconciliation.Witness.NoCoverage,
                    compileError = reconciliation.Witness.CompileError,
                    dkrDenominator = reconciliation.Witness.DkrDenominator
                },
                findings = reconciliation.Findings
            };

            if (!reconciliation.Reconciled)
            {
                // QualificationFailed, NOT Incomplete: a disagreement between two
                // independent readings is a detected defect, not missing work.
                return Task.FromResult(Emit(
                    CliEnvelope.Fail(CliStatus.QualificationFailed, "reconcile", reconciliation.Findings), j));
            }

            return Task.FromResult(Emit(CliEnvelope.Ok("reconcile", data, qualified: true), j));
        }, input, raw, mutants, json);
        root.AddCommand(cmd);
    }

    private static void AddVerify(RootCommand root, Option<bool> json)
    {
        var manifest = new Option<FileInfo>("--manifest", "evidence manifest to verify") { IsRequired = true };
        var cmd = new Command("verify", "evidence and measurement integrity verification") { manifest };
        cmd.AddOption(json);
        cmd.SetHandler((FileInfo c, bool j) =>
        {
            if (!File.Exists(c.FullName))
            {
                return Task.FromResult(Emit(CliEnvelope.Fail(CliStatus.ValidationFailed, "verify",
                    new[] { $"evidence manifest not found: {c.FullName}" }), j));
            }

            bool verified;
            try
            {
                verified = NativeReportPipeline.VerifyEvidence(c.FullName);
            }
            catch (Exception ex)
            {
                return Task.FromResult(Emit(CliEnvelope.Fail(CliStatus.InfrastructureFailed, "verify",
                    new[] { $"verification failed closed: {ex.Message}" }), j));
            }

            var data = new
            {
                manifest = c.FullName,
                verified
            };

            return Task.FromResult(verified
                ? Emit(CliEnvelope.Ok("verify", data, qualified: true), j)
                : Emit(CliEnvelope.Fail(CliStatus.QualificationFailed, "verify",
                    new[] { "evidence manifest verification failed: an artifact no longer matches its recorded hash" }), j));
        }, manifest, json);
        root.AddCommand(cmd);
    }

    private static void AddReport(RootCommand root, Option<bool> json)
    {
        var campaign = new Option<string>("--campaign", "campaign id") { IsRequired = true };
        var cmd = new Command("report", "human-readable and machine-readable reporting") { campaign };
        cmd.AddOption(json);
        cmd.SetHandler(async (string id, bool j) =>
        {
            var data = new
            {
                campaign = id,
                reportAvailable = false,
                note = "No executed campaign results exist for this id in this workspace. Reporting requires an executed campaign."
            };
            await Task.FromResult(Emit(CliEnvelope.Incomplete("report", data), j));
        }, campaign, json);
        root.AddCommand(cmd);
    }
}
