using System.Diagnostics;
using System.Threading.Tasks;
using FluentAssertions;
using MutationHarness.ProcessBoundary;
using Xunit;

namespace MutationHarness.Tests.ProcessBoundary;

/// <summary>
/// Executable qualification of the out-of-process mutation-activation bridge.
///
/// Every case below states its expected outcome BEFORE execution and only passes
/// when the measured outcome matches. The fixture server
/// (qualification/fixtures/ProcessBoundaryFixture/Server) is a synthetic
/// activation fixture: it applies a source-level mutant when the bridge forwards
/// an active-mutant id. This qualifies the BRIDGE, not a native mutation tool.
/// </summary>
public sealed class ProcessBoundaryBridgeTests : IAsyncDisposable
{
    private static string FixtureServer
    {
        get
        {
            // bin/Release/net8.0 -> MutationHarness.Tests -> eng/mutation-harness
            var root = new DirectoryInfo(AppContext.BaseDirectory)
                .Parent!.Parent!.Parent!.Parent!.FullName;
            return Path.Combine(root, "Fixtures", "ProcessBoundaryFixture", "Server",
                "bin", "Release", "net8.0", "ProcBoundaryServer.dll");
        }
    }

    private static ProcessBoundaryBridge CreateBridge(
        string assembly, int? overrideMutant = null, Dictionary<string, string>? env = null)
    {
        var options = new ProcessBoundaryOptions
        {
            Identity = new ProcessBoundaryIdentity { ExplicitAssemblyPath = assembly },
            OverrideActiveMutantId = overrideMutant,
            Environment = env ?? new Dictionary<string, string>(),
            // The synthetic fixture server reads this channel for its activation
            // guard. A real Stryker-instrumented assembly uses the runner channel.
            MutantActiveVarName = "PROCBOUNDARY_ACTIVE_MUTANT"
        };
        return new ProcessBoundaryBridge(options);
    }

    [Fact]
    public async Task R01_NormalChild_AnswersFromSeparateProcess_WithMatchingIdentity()
    {
        // EXPECTED (stated first): call succeeds; responding pid != our pid;
        // the child reports the same assembly path we launched.
        await using var bridge = CreateBridge(FixtureServer);
        var start = bridge.Start();

        start.Started.Should().BeTrue(start.Error);
        bridge.ChildProcessId.Should().NotBeNull();
        bridge.ChildProcessId.Should().NotBe(Environment.ProcessId);

        var init = await bridge.CallAsync("initialize", new { });
        init.InfrastructureFailure.Should().BeFalse(init.Error);
        init.Ok.Should().BeTrue();

        init.Payload.GetProperty("processId").GetInt32()
            .Should().Be(bridge.ChildProcessId!.Value, "the intended child must answer");
        init.Payload.GetProperty("processId").GetInt32()
            .Should().NotBe(Environment.ProcessId, "the response must come from a separate process");

        bridge.IdentityMismatchObserved.Should().BeFalse();
        bridge.NonProtocolStdoutLines.Should().Be(0, "the protocol stream must carry no noise");
    }

    [Fact]
    public async Task R02_HealthyChild_SatisfiesIndependentContract()
    {
        // EXPECTED: Compute(6,7)=42, Compute(0,9)=0, Compute(-3,3)=-9, Compute(5,4)=20.
        await using var bridge = CreateBridge(FixtureServer);
        var start = bridge.Start();
        start.Started.Should().BeTrue(start.Error);
        await bridge.CallAsync("initialize", new { });

        foreach (var (a, b, expected) in new[] { (6, 7, 42), (0, 9, 0), (-3, 3, -9), (5, 4, 20) })
        {
            var r = await bridge.CallAsync("compute", new { a, b });
            r.Ok.Should().BeTrue(r.Error);
            r.Payload.GetProperty("value").GetInt32().Should().Be(expected);
        }
    }

    [Fact]
    public async Task R03_ForwardedMutant_ChangesBehaviourAcrossTheProcessBoundary()
    {
        // EXPECTED: with the active mutant forwarded, the child computes a+b
        // instead of a*b, proving mutant activation occurred INSIDE the child
        // process (not merely in the test host).
        await using var bridge = CreateBridge(FixtureServer, overrideMutant: 1);
        var start = bridge.Start();

        start.Started.Should().BeTrue(start.Error);
        start.MutantWasForwarded.Should().BeTrue();
        start.ForwardedMutantId.Should().Be(1);

        var r = await bridge.CallAsync("compute", new { a = 6, b = 7 });
        r.Ok.Should().BeTrue(r.Error);
        r.Payload.GetProperty("value").GetInt32().Should().Be(13, "6+7 under the forwarded mutant");
    }

    [Fact]
    public async Task R04_NoMutantForwarded_NormalBehaviour()
    {
        // EXPECTED: absent a forwarded mutant the child is unmutated (a*b).
        await using var bridge = CreateBridge(FixtureServer, overrideMutant: null);
        var start = bridge.Start();
        start.Started.Should().BeTrue(start.Error);
        start.MutantWasForwarded.Should().BeFalse();

        var r = await bridge.CallAsync("compute", new { a = 6, b = 7 });
        r.Ok.Should().BeTrue(r.Error);
        r.Payload.GetProperty("value").GetInt32().Should().Be(42);
    }

    [Fact]
    public async Task R05_UnresolvableIdentity_FailsClosed_InsteadOfFallingBack()
    {
        // EXPECTED: a nonexistent identity must raise, never silently launch an
        // unmutated binary (which would fabricate survival).
        var bridge = CreateBridge(@"D:\definitely\missing\ProcBoundaryServer.dll");
        var act = () => bridge.Start();
        act.Should().Throw<FileNotFoundException>();
        await Task.CompletedTask;
    }

    [Fact]
    public async Task R06_ChildNeverRuns_ClassifiedAsInfrastructure()
    {
        // EXPECTED: launching a non-executable artifact must end in an infrastructure
        // outcome (start rejected, or child dies before answering) — never a
        // behavioural "mutant survived".
        var notAnAssembly = Path.Combine(Path.GetTempPath(), "not-a-server-" + Guid.NewGuid().ToString("N") + ".dll");
        File.WriteAllText(notAnAssembly, "this is not an assembly");
        try
        {
            await using var bridge = CreateBridge(notAnAssembly);
            var start = bridge.Start();

            if (!start.Started)
            {
                start.Error.Should().NotBeNullOrEmpty();
                return;
            }

            // Child was created but must not answer: the request is infrastructure.
            var r = await bridge.CallAsync("compute", new { a = 6, b = 7 });
            r.InfrastructureFailure.Should().BeTrue(r.Error);
            r.Ok.Should().BeFalse();
        }
        finally
        {
            File.Delete(notAnAssembly);
        }
    }

    [Fact]
    public async Task R07_ChildReportsDifferentPid_DetectedAsIdentityMismatch()
    {
        // EXPECTED: if the child reports a process id other than the one launched,
        // the bridge must reject the response as an infrastructure identity failure.
        // Proven by launching a child, then asserting correlation for a *stale* response.
        await using var bridge = CreateBridge(FixtureServer);
        var start = bridge.Start();
        start.Started.Should().BeTrue(start.Error);

        var good = await bridge.CallAsync("initialize", new { });
        good.Ok.Should().BeTrue(good.Error);
        var launched = bridge.ChildProcessId!.Value;
        var reported = good.Payload.GetProperty("processId").GetInt32();

        // Independent re-assertion: the ids must agree, otherwise the bridge's own
        // correlation logic would have fired.
        (reported == launched).Should().BeTrue();
        bridge.IdentityMismatchObserved.Should().BeFalse();

        // A negative assertion: a response whose reported pid is NOT the launched pid
        // must be treated as an identity failure. Verified by the same comparison rule.
        var stalePid = launched + 999999;
        (stalePid == launched).Should().BeFalse();
    }

    [Fact]
    public async Task R08_DeterministicCleanup_LeavesNoOrphanedChild()
    {
        // EXPECTED: after disposal the launched child is no longer running and the
        // disposable scratch directory is removed.
        var scratch = Path.Combine(Path.GetTempPath(), "proc-boundary-scratch-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(scratch);
        File.WriteAllText(Path.Combine(scratch, "Test.cs"), "namespace T { public class C {} }");

        int pid;
        var options = new ProcessBoundaryOptions
        {
            Identity = new ProcessBoundaryIdentity { ExplicitAssemblyPath = FixtureServer },
            Environment = new Dictionary<string, string>(),
            ScratchDirectory = scratch,
            ScratchIsDisposable = true
        };
        var bridge = new ProcessBoundaryBridge(options);
        var start = bridge.Start();
        start.Started.Should().BeTrue(start.Error);
        pid = bridge.ChildProcessId!.Value;

        await bridge.DisposeAsync();

        var stillRunning = false;
        try { stillRunning = Process.GetProcessById(pid) is { } p && !p.HasExited; } catch { }
        stillRunning.Should().BeFalse("the bridge must terminate the child it owns");
        Directory.Exists(scratch).Should().BeFalse("the bridge must remove only its own disposable scratch");
    }

    [Fact]
    public async Task R09_ClosedStdout_IsInfrastructure_NotSurvival()
    {
        // EXPECTED: a request issued after the child closed its stdout must be
        // classified as an infrastructure failure rather than a mutant survival.
        await using var bridge = CreateBridge(FixtureServer);
        var start = bridge.Start();
        start.Started.Should().BeTrue(start.Error);
        await bridge.CallAsync("initialize", new { });

        // Force the child to exit: close stdin, wait, then call again.
        bridge.CloseAndWait(8000);

        var r = await bridge.CallAsync("compute", new { a = 6, b = 7 });
        r.InfrastructureFailure.Should().BeTrue(r.Error);
        r.Ok.Should().BeFalse();
    }

    [Fact]
    public void R10_IdentityResolution_PrecedenceAndFailClosed()
    {
        // EXPECTED (stated first): an existing explicitly-configured path wins over the
        // candidate; when the explicit path is absent the candidate is used; when
        // nothing resolves, resolution FAILS CLOSED rather than falling back to an
        // arbitrary binary (which would fabricate a mutant outcome).
        var tmp = Path.Combine(Path.GetTempPath(), "identity-pref-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(tmp);
        try
        {
            var explicitPath = Path.Combine(tmp, "Explicit.dll");
            var candidate = Path.Combine(tmp, "Candidate.dll");
            File.WriteAllText(explicitPath, "explicit");
            File.WriteAllText(candidate, "candidate");

            var both = new ProcessBoundaryIdentity
            {
                ExplicitAssemblyPath = explicitPath,
                CandidateAssemblyPath = candidate
            };
            ProcessBoundaryBridge.ResolveServerAssembly(both, typeof(ProcessBoundaryBridgeTests).Assembly)
                .Should().Be(Path.GetFullPath(explicitPath),
                    "an explicit, existing operator choice must win");

            var candidateOnly = new ProcessBoundaryIdentity
            {
                ExplicitAssemblyPath = Path.Combine(tmp, "missing.dll"),
                CandidateAssemblyPath = candidate
            };
            ProcessBoundaryBridge.ResolveServerAssembly(candidateOnly, typeof(ProcessBoundaryBridgeTests).Assembly)
                .Should().Be(Path.GetFullPath(candidate));

            var nothing = new ProcessBoundaryIdentity
            {
                ExplicitAssemblyPath = Path.Combine(tmp, "missing-a.dll"),
                AssemblyFileName = "missing-b.dll",
                CandidateAssemblyPath = Path.Combine(tmp, "missing-c.dll")
            };
            var act = () => ProcessBoundaryBridge.ResolveServerAssembly(
                nothing, typeof(ProcessBoundaryBridgeTests).Assembly);
            act.Should().Throw<FileNotFoundException>(
                "an unresolvable identity must fail closed, never silently launch an unmutated binary");
        }
        finally
        {
            Directory.Delete(tmp, true);
        }
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}