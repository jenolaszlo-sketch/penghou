using FluentAssertions;
using MutationHarness.Adapters.StrykerJS;
using MutationHarness.Adapters;
using Xunit;

namespace MutationHarness.Tests.Adapters;

public class StrykerJSAdapterTests
{
    [Fact]
    public void ToolId_ReturnsStrykerJS()
    {
        var adapter = new StrykerJSAdapter();
        adapter.ToolId.Should().Be("Stryker-JS");
    }

    [Fact]
    public void GetSupportedOperators_ReturnsExpectedOperators()
    {
        var adapter = new StrykerJSAdapter();
        var operators = adapter.GetSupportedOperators().ToList();

        operators.Should().Contain("ArithmeticOperator");
        operators.Should().Contain("LogicalOperator");
        operators.Should().Contain("ComparisonOperator");
        operators.Count.Should().BeGreaterThan(5);
    }

    [Fact]
    public async Task ValidateConfiguration_ValidConfig_ReturnsValid()
    {
        var adapter = new StrykerJSAdapter();
        var config = new StrykerJSConfiguration
        {
            ProjectRoot = "/tmp/ts-project",
            MutatePatterns = new List<string> { "src/**/*.ts" },
            TestRunner = "vitest",
            Concurrency = 4,
            TimeoutMs = 60000
        };

        Directory.CreateDirectory(config.ProjectRoot);
        File.WriteAllText(Path.Combine(config.ProjectRoot, "package.json"), "{}");

        try
        {
            var result = await adapter.ValidateConfigurationAsync(config);
            result.IsValid.Should().BeTrue();
        }
        finally
        {
            Directory.Delete(config.ProjectRoot, true);
        }
    }

    [Fact]
    public async Task ValidateConfiguration_MissingTestRunner_ReturnsInvalid()
    {
        var adapter = new StrykerJSAdapter();
        var config = new StrykerJSConfiguration
        {
            ProjectRoot = "/tmp/ts-project",
            MutatePatterns = new List<string> { "src/**/*.ts" },
            TestRunner = "",
            Concurrency = 4
        };

        Directory.CreateDirectory(config.ProjectRoot);
        File.WriteAllText(Path.Combine(config.ProjectRoot, "package.json"), "{}");

        try
        {
            var result = await adapter.ValidateConfigurationAsync(config);
            result.IsValid.Should().BeFalse();
            result.Errors.Should().Contain(e => e.Contains("TestRunner"));
        }
        finally
        {
            Directory.Delete(config.ProjectRoot, true);
        }
    }
}

public class StrykerJSConfigurationTests
{
    [Fact]
    public void Validate_ValidConfig_ReturnsValid()
    {
        var config = new StrykerJSConfiguration
        {
            ProjectRoot = "/tmp/test",
            MutatePatterns = new List<string> { "src/**/*.ts" },
            TestRunner = "vitest",
            Concurrency = 4,
            TimeoutMs = 60000
        };

        Directory.CreateDirectory(config.ProjectRoot);
        File.WriteAllText(Path.Combine(config.ProjectRoot, "package.json"), "{}");

        try
        {
            var result = config.Validate();
            result.IsValid.Should().BeTrue();
        }
        finally
        {
            Directory.Delete(config.ProjectRoot, true);
        }
    }

    [Fact]
    public void Validate_MissingMutatePatterns_ReturnsInvalid()
    {
        var config = new StrykerJSConfiguration
        {
            ProjectRoot = "/tmp/test",
            MutatePatterns = new List<string>(),
            TestRunner = "vitest"
        };

        Directory.CreateDirectory(config.ProjectRoot);
        File.WriteAllText(Path.Combine(config.ProjectRoot, "package.json"), "{}");

        try
        {
            var result = config.Validate();
            result.IsValid.Should().BeFalse();
            result.Errors.Should().Contain(e => e.Contains("mutate pattern"));
        }
        finally
        {
            Directory.Delete(config.ProjectRoot, true);
        }
    }
}