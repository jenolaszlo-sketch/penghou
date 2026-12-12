using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MutationHarness.Governance;

/// <summary>
/// Mechanical ownership of the control register.
///
/// The historical defect this replaces: headline control totals were typed into
/// commission narratives, and two of them were arithmetically wrong — one
/// under-counted enforced controls by one and over-counted open by two (which
/// cancelled into a total against a register that did not yet have that many
/// rows), and another reported "8 of 13" over rows that summed to 7. Neither
/// row-level classification was ever wrong; only the derived headline was.
///
/// This type makes the headline un-typeable: totals are computed from the
/// register rows, and a register that does not reconcile is a failed control in
/// its own right.
/// </summary>
public static class ControlRegister
{
    /// <summary>Mutually exclusive, collectively exhaustive classifications.</summary>
    public static readonly string[] Classifications = { "E", "P", "O", "L" };

    /// <summary>
    /// Loads the machine-readable register embedded beside this assembly.
    /// </summary>
    public static ControlRegisterFile Load()
    {
        var assembly = Assembly.GetExecutingAssembly();
        var resource = "control-register.json";

        using var stream = assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException(
                $"control register resource '{resource}' is not embedded; control arithmetic cannot be verified");
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        using var doc = JsonDocument.Parse(buffer.ToArray());

        var file = doc.Deserialize<ControlRegisterFile>(new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        }) ?? throw new InvalidOperationException("control register deserialized to null");

        file.Validate();
        return file;
    }

    /// <summary>
    /// Derives headline totals from the register rows. Fails closed rather than
    /// reporting a total that the rows do not support.
    /// </summary>
    public static RegisterTotals Totals(ControlRegisterFile file)
    {
        var totals = new RegisterTotals
        {
            Total = file.Controls.Count
        };

        foreach (var control in file.Controls)
        {
            switch (control.Classification)
            {
                case "E": totals.Enforced++; break;
                case "P": totals.Partial++; break;
                case "O": totals.Open++; break;
                case "L": totals.PolicyOnly++; break;
            }
        }

        var classified = totals.Enforced + totals.Partial + totals.Open + totals.PolicyOnly;
        if (classified != totals.Total)
        {
            throw new InvalidOperationException(
                $"control register does not reconcile: {classified} classified rows against {totals.Total} total rows");
        }

        return totals;
    }

    /// <summary>
    /// Verifies that every witness named by the register exists as a test method
    /// in the given test assembly, and that every control marked E carries at
    /// least one positive and one negative witness.
    ///
    /// When no test assembly is supplied (the distributable tool package, which
    /// ships the register but not the tests), witness resolution is not claimed:
    /// the register is still loaded and reconciled, and the caller is told
    /// explicitly that witness coverage could not be verified here rather than
    /// being handed a false all-clear.
    /// </summary>
    public static WitnessCoverage VerifyWitnesses(ControlRegisterFile file, Assembly? testAssembly)
    {
        var coverage = new WitnessCoverage();

        HashSet<string> testMethods;
        if (testAssembly is null)
        {
            testMethods = new HashSet<string>(StringComparer.Ordinal);
            coverage.WitnessesVerified = false;
            coverage.Notices.Add(
                "no test assembly was supplied in this context; the register reconciles but witness " +
                "existence was not verified here (run the harness test suite to verify witnesses)");
        }
        else
        {
            testMethods = TestMethodNames(testAssembly);
            coverage.WitnessesVerified = true;
        }

        foreach (var control in file.Controls)
        {
            if (control.Classification != "E")
            {
                coverage.Failures.Add($"{control.Id}: classification '{control.Classification}' carries no enforcement obligation");
                continue;
            }

            if (!coverage.WitnessesVerified) continue;

            foreach (var witness in control.PositiveWitnesses)
            {
                if (!testMethods.Contains(witness))
                {
                    coverage.Failures.Add(
                        $"{control.Id}: positive witness '{witness}' no longer exists in the test assembly");
                }
            }

            foreach (var witness in control.NegativeWitnesses)
            {
                if (!testMethods.Contains(witness))
                {
                    coverage.Failures.Add(
                        $"{control.Id}: negative witness '{witness}' no longer exists in the test assembly");
                }
            }

            if (control.PositiveWitnesses.Length == 0)
                coverage.Failures.Add($"{control.Id}: no positive witness registered");
            if (control.NegativeWitnesses.Length == 0 && string.IsNullOrEmpty(control.WitnessNote))
                coverage.Failures.Add($"{control.Id}: no negative witness and no recorded justification");
        }

        coverage.RegisteredWitnesses = file.Controls
            .SelectMany(c => c.PositiveWitnesses.Concat(c.NegativeWitnesses))
            .Distinct(StringComparer.Ordinal)
            .Count();

        return coverage;
    }

    /// <summary>
    /// Names of every test method in the assembly, so register witness names can
    /// be resolved mechanically rather than by narrative assertion.
    /// </summary>
    public static HashSet<string> TestMethodNames(Assembly assembly)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);

        foreach (var type in assembly.GetTypes())
        {
            if (!type.IsClass || !type.IsPublic) continue;

            foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            {
                if (method.GetCustomAttributes().Any(a =>
                        a.GetType().Name is "FactAttribute" or "TheoryAttribute"))
                {
                    names.Add(method.Name);
                }
            }
        }

        return names;
    }
}

/// <summary>Register file contents.</summary>
public sealed class ControlRegisterFile
{
    [JsonPropertyName("schemaVersion")]
    public string SchemaVersion { get; set; } = string.Empty;

    [JsonPropertyName("contract")]
    public string Contract { get; set; } = string.Empty;

    [JsonPropertyName("controls")]
    public List<ControlDefinition> Controls { get; set; } = new();

    [JsonPropertyName("witnessSuites")]
    public List<WitnessSuite> WitnessSuites { get; set; } = new();

    /// <summary>Fails closed on an internally inconsistent register.</summary>
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(SchemaVersion))
            throw new InvalidOperationException("control register has no schemaVersion");

        if (Controls.Count == 0)
            throw new InvalidOperationException("control register has no controls");

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var control in Controls)
        {
            if (string.IsNullOrWhiteSpace(control.Id))
                throw new InvalidOperationException("control register contains a row with no id");

            if (!seen.Add(control.Id))
                throw new InvalidOperationException(
                    $"control '{control.Id}' appears twice; a duplicated control row cannot be counted");

            if (!ControlRegister.Classifications.Contains(control.Classification))
            {
                throw new InvalidOperationException(
                    $"control '{control.Id}' uses classification '{control.Classification}', " +
                    "which is not in the mutually exclusive vocabulary E/P/O/L");
            }

            if (string.IsNullOrWhiteSpace(control.Mechanism) && control.Classification == "E")
            {
                throw new InvalidOperationException(
                    $"control '{control.Id}' is classified enforced but names no enforcement mechanism");
            }
        }
    }
}

/// <summary>One register row.</summary>
public sealed class ControlDefinition
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("title")]
    public string Title { get; set; } = string.Empty;

    [JsonPropertyName("classification")]
    public string Classification { get; set; } = string.Empty;

    [JsonPropertyName("mechanism")]
    public string Mechanism { get; set; } = string.Empty;

    [JsonPropertyName("positiveWitnesses")]
    public string[] PositiveWitnesses { get; set; } = Array.Empty<string>();

    [JsonPropertyName("negativeWitnesses")]
    public string[] NegativeWitnesses { get; set; } = Array.Empty<string>();

    [JsonPropertyName("witnessNote")]
    public string? WitnessNote { get; set; }
}

/// <summary>A test suite that carries mandatory witnesses.</summary>
public sealed class WitnessSuite
{
    [JsonPropertyName("assembly")]
    public string Assembly { get; set; } = string.Empty;

    [JsonPropertyName("namespace")]
    public string Namespace { get; set; } = string.Empty;

    [JsonPropertyName("class")]
    public string Class { get; set; } = string.Empty;
}

/// <summary>Headline totals derived from register rows.</summary>
public sealed class RegisterTotals
{
    public int Total { get; set; }
    public int Enforced { get; set; }
    public int Partial { get; set; }
    public int Open { get; set; }
    public int PolicyOnly { get; set; }

    public string Describe() =>
        $"{Enforced} of {Total} controls mechanically enforced " +
        $"({Partial} partial, {Open} open, {PolicyOnly} policy-only)";
}

/// <summary>Result of resolving register witnesses against the test assembly.</summary>
public sealed class WitnessCoverage
{
    public List<string> Failures { get; set; } = new();
    public List<string> Notices { get; set; } = new();
    public int RegisteredWitnesses { get; set; }

    /// <summary>True when witnesses were actually resolved in this context.</summary>
    public bool WitnessesVerified { get; set; }

    public bool Complete => Failures.Count == 0;
}