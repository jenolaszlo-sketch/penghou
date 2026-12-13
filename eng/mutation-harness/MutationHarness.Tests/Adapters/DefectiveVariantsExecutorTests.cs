using FluentAssertions;
using MutationHarness.Adapters.DefectiveVariants;
using MutationHarness.Adapters;
using Xunit;

namespace MutationHarness.Tests.Adapters;

public class DefectiveVariantsExecutorTests
{
    [Fact]
    public void ToolId_ReturnsDefectiveVariants()
    {
        var executor = new DefectiveVariantsExecutor();
        executor.ToolId.Should().Be("defective-variants");
    }

    [Fact]
    public void GetSupportedOperators_ReturnsExpectedCategories()
    {
        var executor = new DefectiveVariantsExecutor();
        var operators = executor.GetSupportedOperators().ToList();

        operators.Should().Contain("boolean-condition-inversion");
        operators.Should().Contain("boundary-condition-error");
        operators.Should().Contain("arithmetic-error");
        operators.Should().Contain("incorrect-return-value");
        operators.Should().Contain("removed-validation");
        operators.Should().Contain("incorrect-exception-handling");
        operators.Should().Contain("fail-open-authorization");
        operators.Should().Contain("incorrect-state-transition");
        operators.Should().Contain("incorrect-async-cancellation");
        operators.Should().Contain("mutation-of-unreachable-code");
        operators.Should().Contain("mutation-outside-execution-boundary");
    }

    [Fact]
    public async Task ValidateSpecification_ValidVariant_ReturnsValid()
    {
        var executor = new DefectiveVariantsExecutor();

        // Create a temp file for testing
        var tempFile = Path.GetTempFileName();
        File.WriteAllText(tempFile, "public void Test() { if (x == null) throw new ArgumentNullException(); }");

        try
        {
            var spec = new DefectiveVariantSpecification
            {
                VariantId = "DV-TEST-001",
                SourceFilePath = tempFile,
                MutationDescription = "Boolean condition inversion: null check",
                CodeChange = new CodeChange
                {
                    OriginalCode = "if (x == null) throw new ArgumentNullException();",
                    MutatedCode = "if (false) throw new ArgumentNullException();",
                    StartLine = 1,
                    EndLine = 1
                },
                ExpectedDetectingTest = "GuardClauseTests.NullInput_Throws",
                ExpectedFailureReason = "ArgumentNullException",
                ContractId = "TEST-001",
                Category = "boolean-condition-inversion"
            };

            var result = await executor.ValidateConfigurationAsync(spec);
            result.IsValid.Should().BeTrue();
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public async Task ValidateSpecification_MissingSourceFile_ReturnsInvalid()
    {
        var executor = new DefectiveVariantsExecutor();

        var spec = new DefectiveVariantSpecification
        {
            VariantId = "DV-TEST-001",
            SourceFilePath = "/nonexistent/file.cs",
            MutationDescription = "Test mutation",
            CodeChange = new CodeChange
            {
                OriginalCode = "original",
                MutatedCode = "mutated",
                StartLine = 1,
                EndLine = 1
            },
            ExpectedDetectingTest = "SomeTest",
            ExpectedFailureReason = "SomeException",
            ContractId = "TEST-001"
        };

        var result = await executor.ValidateConfigurationAsync(spec);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.Contains("SourceFilePath"));
    }

    [Fact]
    public async Task ValidateSpecification_InvalidLineRange_ReturnsInvalid()
    {
        var executor = new DefectiveVariantsExecutor();

        var tempFile = Path.GetTempFileName();
        File.WriteAllText(tempFile, "line1\nline2\nline3");

        try
        {
            var spec = new DefectiveVariantSpecification
            {
                VariantId = "DV-TEST-001",
                SourceFilePath = tempFile,
                MutationDescription = "Test mutation",
                CodeChange = new CodeChange
                {
                    OriginalCode = "original",
                    MutatedCode = "mutated",
                    StartLine = 5, // Beyond file length
                    EndLine = 10
                },
                ExpectedDetectingTest = "SomeTest",
                ExpectedFailureReason = "SomeException",
                ContractId = "TEST-001"
            };

            var result = await executor.ValidateConfigurationAsync(spec);
            result.IsValid.Should().BeFalse();
        }
        finally
        {
            File.Delete(tempFile);
        }
    }
}

public class DefectiveVariantSpecificationTests
{
    [Fact]
    public void Validate_ValidSpec_ReturnsValid()
    {
        var tempFile = Path.GetTempFileName();
        File.WriteAllText(tempFile, "test content");

        try
        {
            var spec = new DefectiveVariantSpecification
            {
                VariantId = "DV-TEST-001",
                SourceFilePath = tempFile,
                MutationDescription = "Test mutation",
                CodeChange = new CodeChange
                {
                    OriginalCode = "original",
                    MutatedCode = "mutated",
                    StartLine = 1,
                    EndLine = 1
                },
                ExpectedDetectingTest = "SomeTest",
                ExpectedFailureReason = "SomeException",
                ContractId = "TEST-001"
            };

            var result = spec.Validate();
            result.IsValid.Should().BeTrue();
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public void Validate_EmptyVariantId_ReturnsInvalid()
    {
        var tempFile = Path.GetTempFileName();
        File.WriteAllText(tempFile, "test content");

        try
        {
            var spec = new DefectiveVariantSpecification
            {
                VariantId = "",
                SourceFilePath = tempFile,
                MutationDescription = "Test mutation",
                CodeChange = new CodeChange
                {
                    OriginalCode = "original",
                    MutatedCode = "mutated",
                    StartLine = 1,
                    EndLine = 1
                },
                ExpectedDetectingTest = "SomeTest",
                ExpectedFailureReason = "SomeException",
                ContractId = "TEST-001"
            };

            var result = spec.Validate();
            result.IsValid.Should().BeFalse();
            result.Errors.Should().Contain(e => e.Contains("VariantId"));
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public void Validate_MissingExpectedDetectingTest_ReturnsInvalid()
    {
        var tempFile = Path.GetTempFileName();
        File.WriteAllText(tempFile, "test content");

        try
        {
            var spec = new DefectiveVariantSpecification
            {
                VariantId = "DV-TEST-001",
                SourceFilePath = tempFile,
                MutationDescription = "Test mutation",
                CodeChange = new CodeChange
                {
                    OriginalCode = "original",
                    MutatedCode = "mutated",
                    StartLine = 1,
                    EndLine = 1
                },
                ExpectedDetectingTest = "",
                ExpectedFailureReason = "SomeException",
                ContractId = "TEST-001"
            };

            var result = spec.Validate();
            result.IsValid.Should().BeFalse();
            result.Errors.Should().Contain(e => e.Contains("ExpectedDetectingTest"));
        }
        finally
        {
            File.Delete(tempFile);
        }
    }
}