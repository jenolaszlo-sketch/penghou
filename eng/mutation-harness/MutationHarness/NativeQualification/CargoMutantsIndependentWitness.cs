using System.Text.Json;

namespace MutationHarness.NativeQualification;

/// <summary>
/// INDEPENDENT reconciliation witness for cargo-mutants native reports.
///
/// cargo-mutants (unlike the Stryker family) produces a PAIR of artifacts:
///   mutants.json   — the generated population: one descriptor per mutant
///   outcomes.json  — the executed results: a Baseline control plus one outcome
///                    per mutant, each carrying a native summary string
///
/// This witness deliberately does NOT reuse the production normalizer, the
/// production classification map or the production population aggregation. It
/// re-reads both raw artifacts, derives the population from the descriptors,
/// derives the outcomes from the executed results, and recomputes every metric.
/// Agreement with production output is evidence; disagreement is a detected
/// defect rather than a silent pass.
///
/// Native vocabulary preserved (cargo-mutants 25.0.0):
///   CaughtMutant  -> Killed          the mutant failed a test
///   MissedMutant  -> Survived        the mutant passed every test
///   Timeout       -> TimedOut        the mutant exceeded the configured timeout
///   Unviable      -> CompileError    the mutant could not be built
///   Baseline      -> not a population member (the unmutated control run)
///
/// cargo-mutants has NO coverage concept, so no coverage-aware metric is
/// invented for it; the strict metric instead treats every non-caught outcome
/// as undetected. See D-MD012 for the metrics contract.
/// </summary>
public static class CargoMutantsIndependentWitness
{
    /// <summary>Canonical classification of a native cargo-mutants summary.</summary>
    public static string Classify(string nativeSummary) => nativeSummary.Trim() switch
    {
        "CaughtMutant" => "Killed",
        "MissedMutant" => "Survived",
        "Timeout" => "TimedOut",
        "Unviable" => "CompileError",
        _ => throw new InvalidOperationException(
            $"unrecognized cargo-mutants outcome summary '{nativeSummary}'; " +
            "unsupported classifications must fail closed")
    };

    /// <summary>
    /// Independently reconciles a genuine cargo-mutants evidence pair.
    /// </summary>
    public static CargoWitnessPopulation Reconcile(string mutantsJsonPath, string outcomesJsonPath)
    {
        var population = new CargoWitnessPopulation();

        var mutants = ReadRequiredJson(mutantsJsonPath, "mutants.json");
        var outcomes = ReadRequiredJson(outcomesJsonPath, "outcomes.json");

        // ---- schema recognition: a report we cannot identify is not a report ----
        if (mutants.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidOperationException(
                $"mutants.json is not an array of mutant descriptors (found {mutants.ValueKind}); " +
                "an unrecognized schema must fail closed");
        }

        if (outcomes.ValueKind != JsonValueKind.Object ||
            !outcomes.TryGetProperty("outcomes", out var outcomesEl) ||
            outcomesEl.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidOperationException(
                "outcomes.json has no 'outcomes' array; an unrecognized schema must fail closed");
        }

        // ---- independently enumerate the population -------------------------------
        var identities = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var mutant in mutants.EnumerateArray())
        {
            var identity = IdentityOf(mutant);

            if (identity is null)
            {
                throw new InvalidOperationException(
                    "mutants.json contains a descriptor without an identifiable location; " +
                    "a mutant that cannot be named cannot be counted");
            }

            if (!identities.TryAdd(identity, identity))
            {
                throw new InvalidOperationException(
                    $"duplicate mutant identity '{identity}' in mutants.json; " +
                    "a duplicated population member cannot be counted twice");
            }

            population.Mutants.Add(new CargoWitnessMutant { Identity = identity });
            population.TotalGenerated++;
        }

        if (population.TotalGenerated == 0)
        {
            throw new InvalidOperationException(
                "mutants.json contains no mutants; an empty population cannot be reported as a campaign");
        }

        // ---- independently derive the outcomes -----------------------------------
        var executed = new HashSet<string>(StringComparer.Ordinal);

        foreach (var outcome in outcomesEl.EnumerateArray())
        {
            if (outcome.ValueKind != JsonValueKind.Object)
            {
                throw new InvalidOperationException(
                    "outcomes.json contains a non-object entry; evidence is malformed");
            }

            if (!outcome.TryGetProperty("summary", out var summaryEl) ||
                summaryEl.ValueKind != JsonValueKind.String)
            {
                throw new InvalidOperationException(
                    "outcomes.json entry has no string 'summary'; an outcome without a status " +
                    "cannot be classified");
            }

            var summary = summaryEl.GetString() ?? string.Empty;

            // An outcome describes a mutant result IFF its scenario is an object
            // carrying a Mutant. The control run is identified STRUCTURALLY, not by
            // its summary text: cargo-mutants emits scenario:"Baseline" WITH
            // summary:"Success", so matching on the summary alone misclassifies the
            // unmutated control run as a mutant outcome. Element kinds must be
            // checked before reading properties from them.
            var hasScenario = outcome.TryGetProperty("scenario", out var scenario);
            JsonElement? mutantEl = null;
            if (hasScenario && scenario.ValueKind == JsonValueKind.Object &&
                scenario.TryGetProperty("Mutant", out var innerMutant) &&
                innerMutant.ValueKind == JsonValueKind.Object)
            {
                mutantEl = innerMutant;
            }

            if (mutantEl is null)
            {
                if (hasScenario && scenario.ValueKind == JsonValueKind.String &&
                    (summary == "Success" || summary == "Baseline"))
                {
                    population.Baseline++;
                    continue;
                }

                throw new InvalidOperationException(
                    $"outcomes.json entry is neither a mutant result nor the unmutated control run " +
                    $"(scenario present: {hasScenario}, summary '{summary}'); " +
                    "an unrecognized outcome shape must fail closed");
            }
            var identity = IdentityOf(mutantEl!.Value);
            if (identity is null)
            {
                throw new InvalidOperationException(
                    "outcome references a mutant without an identifiable location");
            }

            if (!executed.Add(identity))
            {
                throw new InvalidOperationException(
                    $"duplicate outcome for mutant '{identity}' in outcomes.json; " +
                    "one terminal disposition per mutant is mandatory");
            }

            if (!identities.ContainsKey(identity))
            {
                throw new InvalidOperationException(
                    $"outcomes.json reports a result for mutant '{identity}' that does not " +
                    "exist in mutants.json; an unexpected additional mutant record must fail closed");
            }

            var classification = Classify(summary);
            population.Apply(classification);
            population.NativeSummaries.Add(summary);
        }

        // ---- every generated mutant must have executed ----------------------------
        var unexecuted = identities.Keys.Where(id => !executed.Contains(id)).ToList();
        if (unexecuted.Count > 0)
        {
            throw new InvalidOperationException(
                $"{unexecuted.Count} generated mutant(s) have no outcome in outcomes.json " +
                $"(first: {unexecuted[0]}); a missing mutant record must fail closed");
        }

        // ---- independently recompute the engine's own reported counts ------------
        foreach (var (key, expected) in new[]
                 {
                     ("total_mutants", population.TotalGenerated),
                     ("caught", population.Caught),
                     ("missed", population.Missed),
                     ("timeout", population.TimedOut),
                     ("unviable", population.Unviable),
                 })
        {
            if (outcomes.TryGetProperty(key, out var reported) &&
                reported.ValueKind == JsonValueKind.Number &&
                reported.TryGetInt32(out var value) &&
                value != expected)
            {
                throw new InvalidOperationException(
                    $"outcomes.json summary '{key}'={value} disagrees with the independently " +
                    $"derived count={expected}; a report whose own totals do not match its rows " +
                    "must fail closed");
            }
        }

        // ---- independently compute metrics ---------------------------------------
        var decided = population.Caught + population.Missed;
        population.DefinitiveKillRatio = decided > 0
            ? (double)population.Caught / decided
            : 0.0;

        // Strict: every generated mutant that was not caught is undetected. Timeouts
        // and unviable mutants are counted here rather than silently removed.
        population.StrictEffectiveness = population.TotalGenerated > 0
            ? (double)population.Caught / population.TotalGenerated
            : 0.0;

        return population;
    }

    /// <summary>
    /// Stable identity for a cargo-mutants mutant descriptor: file, function,
    /// span start and replacement. Two descriptors agreeing on all four are the
    /// same mutant; anything less cannot distinguish them.
    /// </summary>
    public static string? IdentityOf(JsonElement mutant)
    {
        var file = mutant.TryGetProperty("file", out var f) ? f.GetString() : null;
        var replacement = mutant.TryGetProperty("replacement", out var r) ? r.GetString() : null;
        var function = mutant.TryGetProperty("function", out var fn) &&
                       fn.ValueKind == JsonValueKind.Object &&
                       fn.TryGetProperty("function_name", out var name)
            ? name.GetString()
            : null;

        if (string.IsNullOrWhiteSpace(file) || string.IsNullOrWhiteSpace(replacement))
            return null;

        var line = mutant.TryGetProperty("span", out var span) &&
                   span.ValueKind == JsonValueKind.Object &&
                   span.TryGetProperty("start", out var start) &&
                   start.ValueKind == JsonValueKind.Object &&
                   start.TryGetProperty("line", out var lineEl)
            ? lineEl.GetRawText()
            : "?";

        var column = mutant.TryGetProperty("span", out span) &&
                     span.ValueKind == JsonValueKind.Object &&
                     span.TryGetProperty("start", out start) &&
                     start.ValueKind == JsonValueKind.Object &&
                     start.TryGetProperty("column", out var colEl)
            ? colEl.GetRawText()
            : "?";

        return $"{file}:{line}:{column}:{function ?? "<none>"}:{replacement}";
    }

    private static JsonElement ReadRequiredJson(string path, string name)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException($"{name} not found: {path}", path);

        string text;
        try
        {
            text = File.ReadAllText(path);
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"{name} could not be read: {ex.Message}");
        }

        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(text);
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException(
                $"{name} is not valid JSON (line {ex.LineNumber}, position {ex.BytePositionInLine}): " +
                "truncated or malformed evidence must fail closed");
        }

        return doc.RootElement.Clone();
    }
}

/// <summary>Population independently derived from a cargo-mutants evidence pair.</summary>
public sealed class CargoWitnessPopulation
{
    public List<CargoWitnessMutant> Mutants { get; } = new();
    public List<string> NativeSummaries { get; } = new();

    public int TotalGenerated { get; set; }
    public int Caught { get; set; }
    public int Missed { get; set; }
    public int TimedOut { get; set; }
    public int Unviable { get; set; }
    public int Baseline { get; set; }

    public double DefinitiveKillRatio { get; set; }
    public double StrictEffectiveness { get; set; }

    internal void Apply(string classification)
    {
        switch (classification)
        {
            case "Killed": Caught++; break;
            case "Survived": Missed++; break;
            case "TimedOut": TimedOut++; break;
            case "CompileError": Unviable++; break;
            default:
                throw new InvalidOperationException(
                    $"unrecognized canonical classification '{classification}'");
        }
    }

    /// <summary>
    /// Genome (canonical) counts in the harness's 11-outcome vocabulary. The
    /// mapping is explicit and documented rather than implied.
    /// </summary>
    public (int Killed, int Survived, int TimedOut, int CompileError) CanonicalCounts() =>
        (Caught, Missed, TimedOut, Unviable);
}

/// <summary>One mutant as seen by the witness.</summary>
public sealed class CargoWitnessMutant
{
    public string Identity { get; set; } = string.Empty;
    public string NativeStatus { get; set; } = string.Empty;
    public string CanonicalStatus { get; set; } = string.Empty;
}
