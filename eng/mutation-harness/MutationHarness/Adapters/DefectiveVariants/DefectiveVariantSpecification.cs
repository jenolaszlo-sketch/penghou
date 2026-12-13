using System.Text.Json.Serialization;

namespace MutationHarness.Adapters.DefectiveVariants;

/// <summary>
/// Specification for a defective variant to be tested.
/// Per Amendment 02 Section 5: independently defined expected behavior.
/// </summary>
public sealed class DefectiveVariantSpecification
{
    /// <summary>
    /// Unique identifier for this variant.
    /// </summary>
    [JsonPropertyName("variantId")]
    public string VariantId { get; set; } = string.Empty;

    /// <summary>
    /// Path to the source file to mutate.
    /// </summary>
    [JsonPropertyName("sourceFilePath")]
    public string SourceFilePath { get; set; } = string.Empty;

    /// <summary>
    /// Human-readable description of the mutation.
    /// </summary>
    [JsonPropertyName("mutationDescription")]
    public string MutationDescription { get; set; } = string.Empty;

    /// <summary>
    /// The exact code change (before/after).
    /// </summary>
    [JsonPropertyName("codeChange")]
    public CodeChange CodeChange { get; set; } = new();

    /// <summary>
    /// Expected test that should detect the mutation (independently defined).
    /// </summary>
    [JsonPropertyName("expectedDetectingTest")]
    public string ExpectedDetectingTest { get; set; } = string.Empty;

    /// <summary>
    /// Expected failure reason/message.
    /// </summary>
    [JsonPropertyName("expectedFailureReason")]
    public string ExpectedFailureReason { get; set; } = string.Empty;

    /// <summary>
    /// Contract ID this variant tests (e.g., "AND-001", "LAT-001").
    /// </summary>
    [JsonPropertyName("contractId")]
    public string ContractId { get; set; } = string.Empty;

    /// <summary>
    /// Mutation category (boolean-condition, boundary, arithmetic, return-value, validation, exception, authorization, state-transition, async, unreachable, out-of-boundary).
    /// </summary>
    [JsonPropertyName("category")]
    public string Category { get; set; } = string.Empty;

    /// <summary>
    /// Validates the specification.
    /// </summary>
    public ValidationResult Validate()
    {
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(VariantId))
            errors.Add("VariantId is required");

        if (string.IsNullOrWhiteSpace(SourceFilePath))
            errors.Add("SourceFilePath is required");

        if (!File.Exists(SourceFilePath))
            errors.Add($"SourceFilePath does not exist: {SourceFilePath}");

        if (string.IsNullOrWhiteSpace(MutationDescription))
            errors.Add("MutationDescription is required");

        if (string.IsNullOrWhiteSpace(ExpectedDetectingTest))
            errors.Add("ExpectedDetectingTest is required (independently defined oracle)");

        if (string.IsNullOrWhiteSpace(ContractId))
            errors.Add("ContractId is required");

        if (CodeChange == null)
            errors.Add("CodeChange is required");
        else
        {
            if (string.IsNullOrWhiteSpace(CodeChange.OriginalCode))
                errors.Add("CodeChange.OriginalCode is required");
            if (string.IsNullOrWhiteSpace(CodeChange.MutatedCode))
                errors.Add("CodeChange.MutatedCode is required");
            if (CodeChange.StartLine < 1)
                errors.Add("CodeChange.StartLine must be >= 1");
            if (CodeChange.EndLine < CodeChange.StartLine)
                errors.Add("CodeChange.EndLine must be >= StartLine");

            // Validate against file length if file exists
            if (File.Exists(SourceFilePath))
            {
                try
                {
                    var lineCount = File.ReadAllLines(SourceFilePath).Length;
                    if (CodeChange.StartLine > lineCount)
                        errors.Add($"CodeChange.StartLine ({CodeChange.StartLine}) exceeds file length ({lineCount})");
                    if (CodeChange.EndLine > lineCount)
                        errors.Add($"CodeChange.EndLine ({CodeChange.EndLine}) exceeds file length ({lineCount})");
                }
                catch
                {
                    // Ignore file read errors during validation
                }
            }
        }

        return errors.Count == 0
            ? ValidationResult.Valid()
            : ValidationResult.Invalid(errors.ToArray());
    }
}

/// <summary>
/// Represents a code change for a defective variant.
/// </summary>
public sealed class CodeChange
{
    /// <summary>
    /// Original code snippet.
    /// </summary>
    [JsonPropertyName("originalCode")]
    public string OriginalCode { get; set; } = string.Empty;

    /// <summary>
    /// Mutated code snippet.
    /// </summary>
    [JsonPropertyName("mutatedCode")]
    public string MutatedCode { get; set; } = string.Empty;

    /// <summary>
    /// Start line (1-based).
    /// </summary>
    [JsonPropertyName("startLine")]
    public int StartLine { get; set; }

    /// <summary>
    /// End line (1-based, inclusive).
    /// </summary>
    [JsonPropertyName("endLine")]
    public int EndLine { get; set; }
}

/// <summary>
/// Result of executing a defective variant.
/// </summary>
public sealed class DefectiveVariantsResult : MutationResult
{
    /// <summary>
    /// Total variants executed.
    /// </summary>
    public int TotalVariants { get; set; }

    /// <summary>
    /// Variants detected by tests (killed).
    /// </summary>
    public int Detected { get; set; }

    /// <summary>
    /// Variants not detected by tests (survived).
    /// </summary>
    public int Undetected { get; set; }

    /// <summary>
    /// Variants causing build failure.
    /// </summary>
    public int BuildFailures { get; set; }

    /// <summary>
    /// Variants causing test infrastructure errors.
    /// </summary>
    public int TestErrors { get; set; }

    /// <summary>
    /// Detection rate = Detected / (Detected + Undetected).
    /// </summary>
    public double DetectionRate { get; set; }

    /// <summary>
    /// Per-variant execution results.
    /// </summary>
    public List<VariantExecutionResult> VariantResults { get; set; } = new();
}

/// <summary>
/// Result of executing a single defective variant.
/// </summary>
public sealed class VariantExecutionResult
{
    public string VariantId { get; set; } = string.Empty;
    public string ContractId { get; set; } = string.Empty;
    public CanonicalOutcome Outcome { get; set; }
    public string? ActualDetectingTest { get; set; }
    public string? ActualFailureReason { get; set; }
    public bool DetectedAsExpected { get; set; }
    public string? ErrorMessage { get; set; }
    public TimeSpan ExecutionTime { get; set; }
}

/// <summary>
/// Canonical outcome for defective variants (subset).
/// </summary>
public enum CanonicalOutcome
{
    Killed,           // Detected
    Survived,         // Undetected
    CompileError,     // Build failure
    RuntimeError      // Test infrastructure error
}