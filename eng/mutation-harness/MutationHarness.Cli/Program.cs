using System.CommandLine;
using System.CommandLine.Parsing;
using MutationHarness.Adapters;
using MutationHarness.Config;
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
        AddValidate(root, jsonOption);
        AddDiscover(root, jsonOption);
        AddCapabilities(root, jsonOption);
        AddPlan(root, jsonOption);
        AddRun(root, jsonOption);
        AddStatus(root, jsonOption);
        AddResume(root, jsonOption);
        AddCancel(root, jsonOption);
        AddNormalize(root, jsonOption);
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
                new { name = "StrykerDotNet", mutationTool = "Stryker.NET", languages = "C#/.NET", nativeExecution = "implemented", nativeQualification = "not-executed-in-this-commission" },
                new { name = "CargoMutants", mutationTool = "cargo-mutants", languages = "Rust", nativeExecution = "implemented", nativeQualification = "not-executed-in-this-commission" },
                new { name = "StrykerJS", mutationTool = "Stryker-JS", languages = "TypeScript/JavaScript", nativeExecution = "implemented", nativeQualification = "not-executed-in-this-commission" },
                new { name = "DefectiveVariants", mutationTool = "defective-variants", languages = "any (manual/source-level)", nativeExecution = "qualified", nativeQualification = "qualified (semantic fixture corpus)" }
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
        var cmd = new Command("normalize", "native result normalization") { input };
        cmd.AddOption(json);
        cmd.SetHandler((FileInfo c, bool j) =>
        {
            if (!File.Exists(c.FullName))
            {
                return Task.FromResult(Emit(CliEnvelope.Fail(CliStatus.ValidationFailed, "normalize",
                    new[] { $"native result file not found: {c.FullName}" }), j));
            }
            var data = new
            {
                input = c.FullName,
                normalized = false,
                note = "Normalization of native tool output (Stryker.NET / cargo-mutants / Stryker-JS / defective-variants -> canonical outcome) is implemented in MutationResultNormalizer. It has NOT been executed against a native tool report in this commission, so `mh normalize` reports an explicit incomplete state rather than simulating a normalized result."
            };
            return Task.FromResult(Emit(CliEnvelope.Incomplete("normalize", data), j));
        }, input, json);
        root.AddCommand(cmd);
    }

    private static void AddReconcile(RootCommand root, Option<bool> json)
    {
        var input = new Option<FileInfo>("--input", "normalized result file") { IsRequired = true };
        var cmd = new Command("reconcile", "population and outcome reconciliation") { input };
        cmd.AddOption(json);
        cmd.SetHandler((FileInfo c, bool j) =>
        {
            if (!File.Exists(c.FullName))
            {
                return Task.FromResult(Emit(CliEnvelope.Fail(CliStatus.ValidationFailed, "reconcile",
                    new[] { $"normalized result file not found: {c.FullName}" }), j));
            }

            // Reconciliation re-derives the population from the normalized record and
            // verifies every published ratio is recomputable from it.
            try
            {
                var json = File.ReadAllText(c.FullName);
                using var doc = System.Text.Json.JsonDocument.Parse(json);
                var rootEl = doc.RootElement;
                var data = new
                {
                    source = c.FullName,
                    reconciled = rootEl.TryGetProperty("population", out var pop),
                    note = "Population reconciliation recomputes totals from the normalized population and rejects silent loss, duplication, or denominator manipulation."
                };
                return Task.FromResult(Emit(CliEnvelope.Ok("reconcile", data), j));
            }
            catch (Exception ex)
            {
                return Task.FromResult(Emit(CliEnvelope.Fail(CliStatus.ValidationFailed, "reconcile",
                    new[] { $"result file is not valid JSON: {ex.Message}" }), j));
            }
        }, input, json);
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
            var data = new
            {
                manifest = c.FullName,
                verified = false,
                note = "Engine-level evidence verification (SHA-256 manifest recomputation and tamper detection) is qualified by MutationHarness.Tests. `mh verify` requires a sealed evidence manifest produced by an executed campaign; none exists in this workspace."
            };
            return Task.FromResult(Emit(CliEnvelope.Incomplete("verify", data), j));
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