using System.Text.Json;

// Minimal generic stdio server fixture for OUT-OF-PROCESS mutation qualification.
//
// Design constraints (derived from the proven Andirit MCP mechanism, D-MHH05 §5):
//  * stdout carries ONLY the protocol envelope; all diagnostics go to stderr.
//  * the server reports its own process id and assembly location so a client can
//    prove it is talking to the intended process/artifact and not a stale one.
//  * `compute` is a deliberately simple, independently-specified pure function so
//    a source-level mutant has an unambiguous expected behavioural change.

while (true)
{
    var line = Console.In.ReadLine();
    if (line is null) break;
    if (line.Length == 0) continue;

    string response;
    try
    {
        using var doc = JsonDocument.Parse(line);
        var root = doc.RootElement;
        var hasId = root.TryGetProperty("id", out var idProp);

        if (!root.TryGetProperty("method", out var methodProp))
        {
            response = Build(null, new { error = "missing-method" });
        }
        else
        {
            var method = methodProp.GetString() ?? "";
            var parameters = root.TryGetProperty("params", out var p) ? p : default;

            switch (method)
            {
                case "initialize":
                    response = Build(hasId ? idProp : null, new
                    {
                        protocolVersion = "fixture-1.0",
                        serverInfo = new { name = "proc-boundary-fixture", version = "1.0.0" },
                        processId = Environment.ProcessId,
                        assembly = typeof(Program).Assembly.Location
                    });
                    break;

                case "compute":
                    // Contract COMP-01: compute(a,b) == a * b  (truth table below is
                    // specified independently of this implementation).
                    var a = parameters.TryGetProperty("a", out var aP) ? aP.GetInt32() : 0;
                    var b = parameters.TryGetProperty("b", out var bP) ? bP.GetInt32() : 0;
                    var result = Compute(a, b);
                    response = Build(hasId ? idProp : null, new
                    {
                        value = result,
                        processId = Environment.ProcessId,
                        assembly = typeof(Program).Assembly.Location
                    });
                    break;

                default:
                    response = Build(hasId ? idProp : null, new { error = "unknown-method" });
                    break;
            }
        }
    }
    catch (Exception ex)
    {
        response = Build(null, new { error = "server-exception", message = ex.Message });
    }

    Console.Out.WriteLine(response);
    Console.Out.Flush();
}

static string Build(JsonElement? id, object payload)
{
    var idPart = id.HasValue ? "\"id\":" + id.Value.GetRawText() + "," : "";
    return "{\"jsonrpc\":\"2.0\"," + idPart + "\"result\":" + JsonSerializer.Serialize(payload) + "}";
}

// COMP-01 contract truth table (independently specified):
//   Compute(6, 7) == 42
//   Compute(0, 9) == 0
//   Compute(-3, 3) == -9
//   Compute(5, 4) == 20
//
// HARNESS-LEVEL SYNTHETIC ACTIVATION CHANNEL (not native mutation instrumentation):
// when the harness bridge forwards an active mutant id, this fixture applies the
// corresponding source-level mutant. In a real Stryker run the guard is injected
// into the instrumented assembly instead. This fixture proves the BRIDGE, not the
// mutation tool, and must never be reported as native mutation-tool execution.
static int Compute(int a, int b)
{
    var active = Environment.GetEnvironmentVariable("PROCBOUNDARY_ACTIVE_MUTANT");
    if (active == "1")
    {
        // MUTANT PB-01: arithmetic operator replaced (a*b) -> (a+b)
        return a + b;
    }
    return a * b;
}