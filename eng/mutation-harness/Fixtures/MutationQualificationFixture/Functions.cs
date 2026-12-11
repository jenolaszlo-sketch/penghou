namespace MutationQualificationFixture;

/// <summary>
/// Reference implementation for mutation harness qualification fixtures.
///
/// Every function here has INDEPENDENTLY-DEFINED expected behaviour documented as
/// an explicit truth table in the XML comments. Expected behaviour was written
/// BEFORE any mutation was introduced, and derives from the contract statement,
/// not from the implementation. This satisfies Amendment 02 Section 5:
/// "Expected outcomes must be established independently of the mutation adapter
/// implementation."
///
/// Contract IDs map to defective-variants-spec.json.
/// </summary>
public static class Functions
{
    /// <summary>
    /// FX-01: IsPositive(int n) => true iff n > 0.
    ///
    /// Independent truth table (exhaustive bounded domain for {-1, 0, 1}):
    ///   IsPositive(-1) == false
    ///   IsPositive(0)  == false
    ///   IsPositive(1)  == true
    /// </summary>
    public static bool IsPositive(int n)
    {
        return n > 0;
    }

    /// <summary>
    /// FX-02: ClampToRange(int v, int lo, int hi) => lo if v < lo; hi if v > hi; else v.
    ///
    /// Independent truth table (bounded domain v in {0, 5, 20}, lo=5, hi=10):
    ///   ClampToRange(0, 5, 10)  == 5
    ///   ClampToRange(5, 5, 10)  == 5
    ///   ClampToRange(20, 5, 10) == 10
    /// </summary>
    public static int ClampToRange(int v, int lo, int hi)
    {
        if (v < lo) return lo;
        if (v > hi) return hi;
        return v;
    }

    /// <summary>
    /// FX-03: Add(int a, int b) => a + b.
    ///
    /// Independent truth table:
    ///   Add(2, 3)     == 5
    ///   Add(-1, 1)    == 0
    ///   Add(0, 0)     == 0
    /// </summary>
    public static int Add(int a, int b)
    {
        return a + b;
    }

    /// <summary>
    /// FX-04: Divide(int a, int b) => a / b; throws ArgumentException iff b == 0.
    ///
    /// Independent truth table:
    ///   Divide(10, 2) == 5
    ///   Divide(9, 3)  == 3
    ///   Divide(1, 0)  == throws ArgumentException
    /// </summary>
    public static int Divide(int a, int b)
    {
        if (b == 0)
            throw new ArgumentException("Divisor must be non-zero.", nameof(b));
        return a / b;
    }

    /// <summary>
    /// FX-05: CanAccess(string role) => true iff role is one of the permitted roles.
    /// This is an AUTHORIZATION function: removal of validation must be detected.
    ///
    /// Independent truth table:
    ///   CanAccess("admin")  == true
    ///   CanAccess("user")   == true
    ///   CanAccess("guest")  == false
    ///   CanAccess(null)     == false
    /// </summary>
    public static bool CanAccess(string? role)
    {
        if (role is null)
            return false;
        return role == "admin" || role == "user";
    }

    /// <summary>
    /// FX-06: AdvanceState(string current, string input) => next state or null if
    /// the transition is not permitted. Permitted transitions:
    ///   "idle" --start--> "running"
    ///   "running" --stop--> "idle"
    ///   "running" --fail--> "failed"
    ///   "failed" --reset--> "idle"
    /// All other (state, input) pairs return null.
    ///
    /// Independent truth table:
    ///   AdvanceState("idle", "start")     == "running"
    ///   AdvanceState("running", "stop")  == "idle"
    ///   AdvanceState("running", "fail")  == "failed"
    ///   AdvanceState("idle", "stop")     == null
    ///   AdvanceState("failed", "start")  == null
    /// </summary>
    public static string? AdvanceState(string current, string input)
    {
        return (current, input) switch
        {
            ("idle", "start") => "running",
            ("running", "stop") => "idle",
            ("running", "fail") => "failed",
            ("failed", "reset") => "idle",
            _ => null
        };
    }

    /// <summary>
    /// FX-07: CancellableWorkAsync(CancellationToken) => completes normally unless
    /// cancellation is requested, in which case OperationCanceledException is thrown.
    ///
    /// Independent truth table:
    ///   CancellableWorkAsync(CancellationToken.None)                       == returns true
    ///   CancellableWorkAsync(token cancelled before invocation)            == throws OperationCanceledException
    /// </summary>
    public static async Task<bool> CancellableWorkAsync(CancellationToken ct)
    {
        for (int i = 0; i < 1000; i++)
        {
            ct.ThrowIfCancellationRequested();
            await Task.Yield();
        }
        return true;
    }

    /// <summary>
    /// FX-08: Reachable(bool flag) => executes its body only when flag is true.
    /// The body is otherwise-unreachable code; mutating it must NOT be detected
    /// by tests that never set flag=true. Used to verify the harness does not
    /// claim a kill for a mutant that was never executed.
    ///
    /// Independent truth table:
    ///   Reachable(false) == 0   (body never executes)
    ///   Reachable(true)  == 42  (body executes exactly once)
    /// </summary>
    public static int Reachable(bool flag)
    {
        int total = 0;
        if (flag)
        {
            total += 42;
        }
        return total;
    }
}