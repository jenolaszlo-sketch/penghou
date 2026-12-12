namespace NativeQual;

/// <summary>
/// Native mutation qualification fixture — .NET side.
///
/// Every contract carries an independently specified truth table written from the
/// contract statement, not from the implementation. The fixture deliberately
/// mixes killable and unkillable-by-these-tests mutants so a native campaign
/// produces a real, non-trivial population rather than a manufactured 0% or 100%.
/// </summary>
public static class Calculator
{
    /// <summary>NQ-01: Add(a,b) == a + b.</summary>
    public static int Add(int a, int b) => a + b;

    /// <summary>NQ-02: Subtract(a,b) == a - b.</summary>
    public static int Subtract(int a, int b) => a - b;

    /// <summary>
    /// NQ-03: Divide(a,b) == a / b; throws ArgumentException when b == 0.
    /// Truth table: Divide(10,2)=5; Divide(9,3)=3; Divide(1,0) throws.
    /// </summary>
    public static int Divide(int a, int b)
    {
        if (b == 0)
            throw new ArgumentException("Divisor must be non-zero.", nameof(b));
        return a / b;
    }

    /// <summary>
    /// NQ-04: IsAdult(age) == age >= 18.
    /// Truth table: IsAdult(17)=false; IsAdult(18)=true; IsAdult(25)=true.
    /// NOTE: no negative or zero case is tested, so the boundary at 0 and the
    /// negative domain are INTENTIONALLY uncovered, producing genuine survivors.
    /// </summary>
    public static bool IsAdult(int age) => age >= 18;

    /// <summary>
    /// NQ-05: Clamp(v,lo,hi) == lo if v<lo, hi if v>hi, else v.
    /// </summary>
    public static int Clamp(int v, int lo, int hi)
    {
        if (v < lo) return lo;
        if (v > hi) return hi;
        return v;
    }
}