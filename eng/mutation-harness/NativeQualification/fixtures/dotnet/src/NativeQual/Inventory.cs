using System.Collections.Generic;
using System.Linq;

namespace NativeQual;

/// <summary>
/// NQ-06..NQ-09: deliberately contains mutants that these tests CANNOT kill,
/// producing genuine survivors and genuine uncovered code so the native
/// population is representative rather than manufactured.
/// </summary>
public sealed class Inventory
{
    private readonly List<string> _items = new();

    /// <summary>NQ-06: Count == number of items added.</summary>
    public int Count => _items.Count;

    /// <summary>NQ-07: Add appends the item.</summary>
    public void Add(string item) => _items.Add(item);

    /// <summary>NQ-08: Contains reports whether the item was added.</summary>
    public bool Contains(string item) => _items.Contains(item);

    /// <summary>
    /// NQ-09: Format returns a comma-separated list.
    /// INTENTIONALLY UNTESTED — its mutants are genuine survivors.
    /// </summary>
    public string Format() => string.Join(",", _items);
}