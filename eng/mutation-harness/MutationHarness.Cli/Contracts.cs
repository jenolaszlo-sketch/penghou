using System.Text.Json;
using System.Text.Json.Serialization;

namespace MutationHarness.Cli;

/// <summary>
/// Deterministic CLI exit codes. A failed qualification must never be
/// indistinguishable from success (Amendment Phase C.3).
/// </summary>
public static class ExitCodes
{
    public const int Success = 0;                 // command completed and (where applicable) qualification passed
    public const int ValidationFailed = 1;        // configuration/target validation rejected
    public const int QualificationFailed = 2;     // measurement or mandatory-control failure (NOT success)
    public const int InfrastructureFailed = 3;     // environment/tooling failure (NOT a behavioural result)
    public const int Unsupported = 4;             // requested capability unsupported/deferred
    public const int Cancelled = 130;             // interrupted by operator (SIGINT)
}

/// <summary>
/// Machine-consumable status. Never collapse "ok" and "incomplete" into one value.
/// </summary>
public enum CliStatus
{
    Ok,
    ValidationFailed,
    QualificationFailed,
    InfrastructureFailed,
    Unsupported,
    Incomplete,
    Cancelled
}

/// <summary>
/// Stable, versioned JSON envelope. schemaVersion is part of the contract.
/// </summary>
public sealed class CliEnvelope
{
    [JsonPropertyName("schemaVersion")]
    public string SchemaVersion { get; init; } = "1.0.0";

    [JsonPropertyName("command")]
    public string Command { get; init; } = string.Empty;

    [JsonPropertyName("status")]
    public string Status { get; init; } = nameof(CliStatus.Ok);

    [JsonPropertyName("qualified")]
    public bool? Qualified { get; init; }

    [JsonPropertyName("data")]
    public object? Data { get; init; }

    [JsonPropertyName("errors")]
    public List<string> Errors { get; init; } = new();

    [JsonPropertyName("warnings")]
    public List<string> Warnings { get; init; } = new();

    public static CliEnvelope Ok(string command, object data) =>
        new() { Command = command, Status = nameof(CliStatus.Ok), Data = data };

    public static CliEnvelope Ok(string command, object data, bool qualified) =>
        new() { Command = command, Status = nameof(CliStatus.Ok), Qualified = qualified, Data = data };

    public static CliEnvelope Incomplete(string command, object data, IEnumerable<string>? warnings = null) =>
        new() { Command = command, Status = nameof(CliStatus.Incomplete), Qualified = null, Data = data, Warnings = warnings?.ToList() ?? new() };

    public static CliEnvelope Unsupported(string command, string reason) =>
        new() { Command = command, Status = nameof(CliStatus.Unsupported), Qualified = false, Errors = { reason } };

    public static CliEnvelope Fail(CliStatus status, string command, IEnumerable<string> errors) =>
        new()
        {
            Command = command,
            Status = status switch
            {
                CliStatus.ValidationFailed => nameof(CliStatus.ValidationFailed),
                CliStatus.QualificationFailed => nameof(CliStatus.QualificationFailed),
                CliStatus.InfrastructureFailed => nameof(CliStatus.InfrastructureFailed),
                CliStatus.Cancelled => nameof(CliStatus.Cancelled),
                _ => nameof(CliStatus.Incomplete)
            },
            Qualified = false,
            Errors = errors.ToList()
        };

    public int ExitCode() => Status switch
    {
        nameof(CliStatus.Ok) => ExitCodes.Success,
        nameof(CliStatus.Incomplete) => ExitCodes.Unsupported,
        nameof(CliStatus.ValidationFailed) => ExitCodes.ValidationFailed,
        nameof(CliStatus.QualificationFailed) => ExitCodes.QualificationFailed,
        nameof(CliStatus.InfrastructureFailed) => ExitCodes.InfrastructureFailed,
        nameof(CliStatus.Unsupported) => ExitCodes.Unsupported,
        nameof(CliStatus.Cancelled) => ExitCodes.Cancelled,
        _ => ExitCodes.InfrastructureFailed
    };

    public string ToJson() => JsonSerializer.Serialize(this, new JsonSerializerOptions
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    });
}

/// <summary>Identity of the sealed harness, reported by `version`.</summary>
public sealed class HarnessIdentity
{
    public const string HarnessVersion = "1.0.0";
    public const string MeasurementContract = "PENGHOU-MUTATION-CONTRACT-2026-R1";
    public const string MeasurementContractVersion = "1.0.0";
    public const string AdapterSchemaVersion = "1.0.0";
    public const string ResultSchemaVersion = "1.0.0";
}