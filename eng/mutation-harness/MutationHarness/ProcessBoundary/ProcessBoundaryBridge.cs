using System.Diagnostics;
using System.Reflection;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using LogLevel = Microsoft.Extensions.Logging.LogLevel;
using ILogger = Microsoft.Extensions.Logging.ILogger;

namespace MutationHarness.ProcessBoundary;

/// <summary>
/// Reusable out-of-process mutation-activation bridge.
///
/// Implements the mechanism proven by the Andirit MCP hardening work (D-MHH05 §5),
/// generalised so the harness carries no dependency on Andirit production code:
///
///   1. Assembly identity resolution — prefer the copy NEXT TO THE TEST ASSEMBLY,
///      because an instrumented build is injected there and the launched child must
///      load THAT copy. Fall back to an explicitly supplied candidate path.
///   2. Child-process launch independent of the test host.
///   3. Active-mutant forwarding — read the active mutant id from (a) the runner's
///      control env var, or (b) an in-process reflection channel on the instrumented
///      assembly, then forward it to the child through its own env var.
///   4. Test-to-process correlation — an independent line-protocol client that
///      shares no code with the server, correlating responses by request id and
///      asserting the responding process/assembly identity.
///   5. Deterministic lifecycle — close stdin, bounded wait, kill tree, dispose,
///      delete disposable scratch.
///
/// This class proves the BRIDGE. It is not a mutation tool and does not inject
/// instrumentation; see the ProcessBoundaryFixture for the synthetic-activation
/// qualification, which must not be reported as native mutation-tool execution.
/// </summary>
public sealed class ProcessBoundaryBridge : IAsyncDisposable
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly ProcessBoundaryOptions _options;
    private readonly Microsoft.Extensions.Logging.ILogger _logger;
    private Process? _process;
    private int _nextId;
    private bool _disposed;

    public ProcessBoundaryBridge(ProcessBoundaryOptions options, Microsoft.Extensions.Logging.ILogger? logger = null)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _logger = logger ?? NullLogger.Instance;
    }

    /// <summary>Id of the process actually launched, or null if never started.</summary>
    public int? ChildProcessId => _process?.Id;

    /// <summary>Absolute path of the assembly the child was actually launched with.</summary>
    public string? LaunchedAssemblyPath { get; private set; }

    /// <summary>Stdout lines that were not valid protocol envelopes (detected, not ignored).</summary>
    public int NonProtocolStdoutLines { get; private set; }

    /// <summary>
    /// True when the bridge observed a live child that reported a *different*
    /// assembly path or process id than the one the bridge launched.
    /// </summary>
    public bool IdentityMismatchObserved { get; private set; }

    // ---------------------------------------------------------------- 1. identity

    /// <summary>
    /// Resolves which assembly the child must be launched with. Preference order:
    ///   1. an explicitly configured absolute path (operator's explicit choice);
    ///   2. the copy next to the calling (test) assembly — where instrumented
    ///      builds are injected;
    ///   3. the supplied candidate path.
    /// Throws when nothing resolvable exists: an unresolvable identity is an
    /// infrastructure failure, never a silent fallback to an unmutated binary.
    /// </summary>
    public static string ResolveServerAssembly(ProcessBoundaryIdentity identity, Assembly? testAssembly = null)
    {
        var candidates = new List<string>(3);

        if (!string.IsNullOrWhiteSpace(identity.ExplicitAssemblyPath))
            candidates.Add(identity.ExplicitAssemblyPath);

        // Copy next to the test assembly: instrumented builds land here.
        var asmDir = Path.GetDirectoryName(
            (testAssembly ?? typeof(ProcessBoundaryBridge).Assembly).Location);
        if (!string.IsNullOrEmpty(asmDir) && !string.IsNullOrWhiteSpace(identity.AssemblyFileName))
        {
            var local = Path.Combine(asmDir, identity.AssemblyFileName);
            candidates.Add(local);
        }

        if (!string.IsNullOrWhiteSpace(identity.CandidateAssemblyPath))
            candidates.Add(identity.CandidateAssemblyPath);

        // Also honour an inherited/host-process working directory, but only as a
        // last resort and only when it resolves to an existing file.
        foreach (var candidate in candidates)
        {
            if (!string.IsNullOrWhiteSpace(candidate) && File.Exists(candidate))
                return Path.GetFullPath(candidate);
        }

        throw new FileNotFoundException(
            $"Process-boundary identity could not be resolved. Tried: {string.Join(" | ", candidates.Where(c => !string.IsNullOrWhiteSpace(c)))}",
            candidates.FirstOrDefault() ?? string.Empty);
    }

    // ------------------------------------------------------------- 2/3. launch

    /// <summary>
    /// Launches the child process with the resolved assembly and forwards the
    /// active mutant id (when present) through the child's env-var channel.
    /// </summary>
    public ProcessBoundaryStartResult Start(Assembly? testAssembly = null)
    {
        if (_process is not null)
            throw new InvalidOperationException("Bridge already started.");

        var serverDll = ResolveServerAssembly(_options.Identity, testAssembly);
        LaunchedAssemblyPath = serverDll;

        var psi = new ProcessStartInfo
        {
            FileName = _options.RunnerExecutable,          // e.g. "dotnet"
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        psi.ArgumentList.Add(serverDll);

        foreach (var kv in _options.Environment)
            psi.Environment[kv.Key] = kv.Value;

        psi.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";

        // ---- 3. active-mutant forwarding --------------------------------
        var activeMutant = ReadActiveMutantId(testAssembly);
        var forwarded = false;
        if (activeMutant is int id && id >= 0 && _options.ForwardActiveMutant)
        {
            psi.Environment[_options.MutantControlVarName] = _options.MutantActiveVarName;
            psi.Environment[_options.MutantActiveVarName] = id.ToString();
            forwarded = true;
        }

        try
        {
            _process = Process.Start(psi);
        }
        catch (Exception ex)
        {
            return new ProcessBoundaryStartResult
            {
                Started = false,
                ResolvedAssemblyPath = serverDll,
                ForwardedMutantId = forwarded ? activeMutant : null,
                Error = $"Failed to start child process: {ex.Message}"
            };
        }

        if (_process is null)
        {
            return new ProcessBoundaryStartResult
            {
                Started = false,
                ResolvedAssemblyPath = serverDll,
                Error = "Process.Start returned null."
            };
        }

        return new ProcessBoundaryStartResult
        {
            Started = true,
            ResolvedAssemblyPath = serverDll,
            ChildProcessId = _process.Id,
            ForwardedMutantId = forwarded ? activeMutant : null,
            MutantWasForwarded = forwarded
        };
    }

    /// <summary>
    /// Resolves the active mutant id using, in order:
    ///  (a) the runner's control variable (the VSTest/runner channel);
    ///  (b) an in-process reflection channel on the instrumented assembly's
    ///      MutantControl.ActiveMutant static (public or non-public);
    ///  (c) an explicit override set by the caller.
    /// Returns null for an uninstrumented (ordinary) process — which is a normal
    /// condition, not an error.
    /// </summary>
    public int? ReadActiveMutantId(Assembly? testAssembly = null)
    {
        if (_options.OverrideActiveMutantId is int overrideId)
            return overrideId;

        // (a) runner control-var channel
        var controlVar = Environment.GetEnvironmentVariable(_options.MutantControlVarName);
        if (!string.IsNullOrEmpty(controlVar) &&
            int.TryParse(Environment.GetEnvironmentVariable(controlVar), out var envId))
        {
            return envId;
        }

        // (b) in-process reflection channel on the instrumented assembly
        var asm = testAssembly ?? _options.InstrumentedAssemblyProbe ?? typeof(ProcessBoundaryBridge).Assembly;
        try
        {
            Type[] types;
            try { types = asm.GetTypes(); }
            catch (System.Reflection.ReflectionTypeLoadException rtle)
            { types = rtle.Types.Where(t => t is not null).ToArray()!; }

            var control = types.FirstOrDefault(t => t.Name == "MutantControl");
            if (control is null) return null;

            const System.Reflection.BindingFlags flags =
                System.Reflection.BindingFlags.Static |
                System.Reflection.BindingFlags.Public |
                System.Reflection.BindingFlags.NonPublic;

            var prop = control.GetProperty("ActiveMutant", flags);
            var field = control.GetField("ActiveMutant", flags);
            var raw = prop?.GetValue(null) ?? field?.GetValue(null);
            if (raw is int id) return id;
        }
        catch
        {
            // Not an instrumented assembly — no mutant to forward.
        }

        return null;
    }

    // ---------------------------------------------- 4. client and correlation

    /// <summary>
    /// Sends a request over the child's stdin and returns the correlated response,
    /// verifying that the *responding* process and assembly are the ones launched.
    /// </summary>
    public async Task<ProcessBoundaryResponse> CallAsync(
        string method, object? parameters, CancellationToken ct = default)
    {
        if (_process is null || _process.HasExited)
        {
            return ProcessBoundaryResponse.Infrastructure(
                $"child process is not running (exited={_process?.HasExited.ToString() ?? "null"})");
        }

        var id = ++_nextId;
        var request = JsonSerializer.Serialize(new { jsonrpc = "2.0", id, method, @params = parameters });
        try
        {
            await _process.StandardInput.WriteLineAsync(request);
            await _process.StandardInput.FlushAsync();
        }
        catch (Exception ex)
        {
            return ProcessBoundaryResponse.Infrastructure($"failed writing to child stdin: {ex.Message}");
        }

        while (true)
        {
            Task<string?> read;
            try { read = _process.StandardOutput.ReadLineAsync(); }
            catch (Exception ex)
            {
                return ProcessBoundaryResponse.Infrastructure($"failed reading child stdout: {ex.Message}");
            }

            var completed = await Task.WhenAny(read, Task.Delay(_options.ResponseTimeout, ct));
            if (completed != read)
            {
                return ProcessBoundaryResponse.Infrastructure(
                    $"no response to '{method}' within {_options.ResponseTimeout.TotalSeconds}s (timeout is an infrastructure outcome unless evidence shows otherwise)");
            }

            string? line;
            try { line = await read; }
            catch (Exception ex)
            {
                return ProcessBoundaryResponse.Infrastructure($"child stdout read failed: {ex.Message}");
            }

            if (line is null)
            {
                return ProcessBoundaryResponse.Infrastructure(
                    "child closed stdout before responding (process boundary broken)");
            }

            // Protocol-stream integrity: detect non-protocol noise rather than discard it.
            if (line.Length == 0 || !line.TrimStart().StartsWith('{'))
            {
                NonProtocolStdoutLines++;
                continue;
            }

            JsonDocument doc;
            try { doc = JsonDocument.Parse(line); }
            catch
            {
                NonProtocolStdoutLines++;
                continue;
            }

            using (doc)
            {
                var root = doc.RootElement;
                if (!root.TryGetProperty("id", out var idEl) ||
                    idEl.ValueKind != JsonValueKind.Number ||
                    idEl.GetInt32() != id)
                {
                    continue; // not our response
                }

                var payload = root.TryGetProperty("result", out var res) ? res.Clone() : default;

                // Correlation: the responding process/assembly must be the launched one.
                if (payload.ValueKind == JsonValueKind.Object)
                {
                    if (payload.TryGetProperty("processId", out var pidEl) &&
                        pidEl.ValueKind == JsonValueKind.Number &&
                        _process is not null && pidEl.GetInt32() != _process.Id)
                    {
                        IdentityMismatchObserved = true;
                        return ProcessBoundaryResponse.Infrastructure(
                            $"process identity mismatch: launched pid {_process.Id} but processId {pidEl.GetInt32()} answered");
                    }

                    if (payload.TryGetProperty("assembly", out var asmEl) &&
                        asmEl.ValueKind == JsonValueKind.String &&
                        LaunchedAssemblyPath is not null)
                    {
                        var reported = asmEl.GetString();
                        var launched = LaunchedAssemblyPath;
                        var normalizedReported = NormalizePath(reported);
                        var normalizedLaunched = NormalizePath(launched);
                        if (!string.Equals(normalizedReported, normalizedLaunched, StringComparison.OrdinalIgnoreCase))
                        {
                            IdentityMismatchObserved = true;
                            return ProcessBoundaryResponse.Infrastructure(
                                $"assembly identity mismatch: launched '{launched}' but child reported '{reported}'");
                        }
                    }
                }

                return ProcessBoundaryResponse.Success(payload);
            }
        }
    }

    private static string? NormalizePath(string? p)
    {
        if (string.IsNullOrWhiteSpace(p)) return p;
        try { return Path.GetFullPath(p); } catch { return p; }
    }

    /// <summary>Closes stdin and waits up to the bound for natural exit.</summary>
    public bool CloseAndWait(int milliseconds)
    {
        if (_process is null) return true;
        try
        {
            if (!_process.HasExited) _process.StandardInput.Close();
            return _process.WaitForExit(milliseconds);
        }
        catch { return false; }
    }

    // ---------------------------------------------------------- 5. lifecycle

    public async ValueTask DisposeAsync()
    {
        if (_disposed) return;
        _disposed = true;

        var p = _process;
        if (p is not null)
        {
            try
            {
                if (!p.HasExited)
                {
                    try { p.StandardInput.Close(); } catch { }
                    if (!p.WaitForExit(5000))
                    {
                        try { p.Kill(entireProcessTree: true); } catch { }
                    }
                }
            }
            catch
            {
                try { p.Kill(entireProcessTree: true); } catch { }
            }

            p.Dispose();

            // Only ever remove scratch the bridge itself created.
            if (_options.ScratchDirectory is { } scratch &&
                _options.ScratchIsDisposable &&
                Directory.Exists(scratch) &&
                scratch.StartsWith(Path.GetTempPath(), StringComparison.OrdinalIgnoreCase))
            {
                try { Directory.Delete(scratch, true); } catch { }
            }
        }

        _process = null;
        await Task.CompletedTask;
    }

    private sealed class NullLogger : Microsoft.Extensions.Logging.ILogger
    {
        public static readonly NullLogger Instance = new();
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => false;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) { }
    }
}

/// <summary>Options for <see cref="ProcessBoundaryBridge"/>.</summary>
public sealed class ProcessBoundaryOptions
{
    /// <summary>Executable used to launch the assembly (default "dotnet").</summary>
    public string RunnerExecutable { get; set; } = "dotnet";

    /// <summary>How to locate the assembly to launch.</summary>
    public ProcessBoundaryIdentity Identity { get; set; } = new();

    /// <summary>Environment for the child process.</summary>
    public Dictionary<string, string> Environment { get; set; } = new();

    /// <summary>Env var the *runner* sets to name the control variable.</summary>
    public string MutantControlVarName { get; set; } = "STRYKER_MUTANT_ID_CONTROL_VAR";

    /// <summary>Env var forwarded into the child carrying the active mutant id.</summary>
    public string MutantActiveVarName { get; set; } = "STRYKER_ACTIVE_MUTANT_ID";

    /// <summary>When true, forward a resolved active mutant id to the child.</summary>
    public bool ForwardActiveMutant { get; set; } = true;

    /// <summary>Explicit mutant id override (bypasses the runner/reflection channels).</summary>
    public int? OverrideActiveMutantId { get; set; }

    /// <summary>Assembly to probe via reflection for the in-process MutantControl.</summary>
    public System.Reflection.Assembly? InstrumentedAssemblyProbe { get; set; }

    /// <summary>Per-response timeout; a timeout is classified as infrastructure.</summary>
    public TimeSpan ResponseTimeout { get; set; } = TimeSpan.FromSeconds(60);

    /// <summary>Disposable scratch directory the bridge may delete on dispose.</summary>
    public string? ScratchDirectory { get; set; }

    /// <summary>Must be true before the bridge deletes <see cref="ScratchDirectory"/>.</summary>
    public bool ScratchIsDisposable { get; set; }
}

/// <summary>Identity inputs for resolving the child assembly.</summary>
public sealed class ProcessBoundaryIdentity
{
    /// <summary>Operator-specified absolute path; highest precedence when it exists.</summary>
    public string? ExplicitAssemblyPath { get; set; }

    /// <summary>File name to look for next to the calling assembly (e.g. "My.Server.dll").</summary>
    public string AssemblyFileName { get; set; } = string.Empty;

    /// <summary>Fallback absolute/relative candidate path.</summary>
    public string? CandidateAssemblyPath { get; set; }
}

/// <summary>Outcome of launching the child process.</summary>
public sealed class ProcessBoundaryStartResult
{
    public bool Started { get; set; }
    public string? ResolvedAssemblyPath { get; set; }
    public int? ChildProcessId { get; set; }
    public bool MutantWasForwarded { get; set; }
    public int? ForwardedMutantId { get; set; }
    public string? Error { get; set; }
}

/// <summary>
/// A response from the child. <see cref="InfrastructureFailure"/> distinguishes an
/// infrastructure/boundary outcome from a successful protocol exchange, so callers
/// cannot mistake a boundary failure for a behavioural result.
/// </summary>
public sealed class ProcessBoundaryResponse
{
    public bool Ok { get; private init; }
    public bool InfrastructureFailure { get; private init; }
    public JsonElement Payload { get; private init; }
    public string? Error { get; private init; }

    public static ProcessBoundaryResponse Success(JsonElement payload) =>
        new() { Ok = true, Payload = payload };

    public static ProcessBoundaryResponse Infrastructure(string error) =>
        new() { Ok = false, InfrastructureFailure = true, Error = error };
}