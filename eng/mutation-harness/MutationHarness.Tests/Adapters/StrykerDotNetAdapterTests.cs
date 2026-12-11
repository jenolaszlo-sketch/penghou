using FluentAssertions;
using MutationHarness.Adapters.StrykerDotNet;
using MutationHarness.Adapters;
using Xunit;

namespace MutationHarness.Tests.Adapters;

public class StrykerDotNetAdapterTests
{
    [Fact]
    public void ToolId_ReturnsStrykerDotNet()
    {
        var adapter = new StrykerDotNetAdapter();
        adapter.ToolId.Should().Be("Stryker.NET");
    }

    [Fact]
    public void GetSupportedOperators_ReturnsExpectedOperators()
    {
        var adapter = new StrykerDotNetAdapter();
        var operators = adapter.GetSupportedOperators().ToList();

        operators.Should().Contain("ArithmeticOperator");
        operators.Should().Contain("LogicalOperator");
        operators.Should().Contain("ComparisonOperator");
        operators.Should().Contain("NullCheck");
        operators.Should().Contain("ConditionalOperator");
        operators.Count.Should().BeGreaterThan(10);
    }

    [Fact]
    public async Task ValidateConfiguration_ValidConfig_ReturnsValid()
    {
        var adapter = new StrykerDotNetAdapter();
        var config = new StrykerConfiguration
        {
            ProjectPath = "src/Project.csproj",
            TestProjects = new List<string> { "tests/Project.Tests.csproj" },
            ConfigFilePath = "stryker-config.json",
            WorkingDirectory = "/tmp"
        };

        var result = await adapter.ValidateConfigurationAsync(config);
        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public async Task ValidateConfiguration_MissingProject_ReturnsInvalid()
    {
        var adapter = new StrykerDotNetAdapter();
        var config = new StrykerConfiguration
        {
            ProjectPath = "",
            TestProjects = new List<string> { "tests/Project.Tests.csproj" },
            ConfigFilePath = "stryker-config.json",
            WorkingDirectory = "/tmp"
        };

        var result = await adapter.ValidateConfigurationAsync(config);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.Contains("ProjectPath"));
    }

    [Fact]
    public async Task ValidateConfiguration_MissingTestProjects_ReturnsInvalid()
    {
        var adapter = new StrykerDotNetAdapter();
        var config = new StrykerConfiguration
        {
            ProjectPath = "src/Project.csproj",
            TestProjects = new List<string>(),
            ConfigFilePath = "stryker-config.json",
            WorkingDirectory = "/tmp"
        };

        var result = await adapter.ValidateConfigurationAsync(config);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.Contains("TestProject"));
    }

    [Fact]
    public async Task ValidateConfiguration_InvalidConcurrency_ReturnsInvalid()
    {
        var adapter = new StrykerDotNetAdapter();
        var config = new StrykerConfiguration
        {
            ProjectPath = "src/Project.csproj",
            TestProjects = new List<string> { "tests/Project.Tests.csproj" },
            ConfigFilePath = "stryker-config.json",
            WorkingDirectory = "/tmp",
            MaxConcurrentTestRunners = 0
        };

        var result = await adapter.ValidateConfigurationAsync(config);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.Contains("MaxConcurrentTestRunners"));
    }
}

public class StrykerConfigurationTests
{
    [Fact]
    public void Validate_ValidConfig_ReturnsValid()
    {
        var config = new StrykerConfiguration
        {
            ProjectPath = "src/Project.csproj",
            TestProjects = new List<string> { "tests/Project.Tests.csproj" },
            ConfigFilePath = "stryker-config.json",
            WorkingDirectory = "/tmp"
        };

        var result = config.Validate();
        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public void Validate_EmptyProjectPath_ReturnsInvalid()
    {
        var config = new StrykerConfiguration
        {
            ProjectPath = "",
            TestProjects = new List<string> { "tests/Project.Tests.csproj" },
            ConfigFilePath = "stryker-config.json",
            WorkingDirectory = "/tmp"
        };

        var result = config.Validate();
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.Contains("ProjectPath"));
    }

    [Fact]
    public void Validate_TimeoutTooLow_ReturnsInvalid()
    {
        var config = new StrykerConfiguration
        {
            ProjectPath = "src/Project.csproj",
            TestProjects = new List<string> { "tests/Project.Tests.csproj" },
            ConfigFilePath = "stryker-config.json",
            WorkingDirectory = "/tmp",
            TimeoutMs = 500
        };

        var result = config.Validate();
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.Contains("TimeoutMs"));
    }
}