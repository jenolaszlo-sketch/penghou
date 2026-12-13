using FluentAssertions;
using MutationHarness.Adapters.CargoMutants;
using MutationHarness.Adapters;
using Xunit;

namespace MutationHarness.Tests.Adapters;

public class CargoMutantsAdapterTests
{
    [Fact]
    public void ToolId_ReturnsCargoMutants()
    {
        var adapter = new CargoMutantsAdapter();
        adapter.ToolId.Should().Be("cargo-mutants");
    }

    [Fact]
    public void GetSupportedOperators_ReturnsExpectedOperators()
    {
        var adapter = new CargoMutantsAdapter();
        var operators = adapter.GetSupportedOperators().ToList();

        operators.Should().Contain("arithmetic");
        operators.Should().Contain("logic");
        operators.Should().Contain("comparison");
        operators.Count.Should().BeGreaterThan(5);
    }

    [Fact]
    public async Task ValidateConfiguration_ValidConfig_ReturnsValid()
    {
        var adapter = new CargoMutantsAdapter();
        var config = new CargoMutantsConfiguration
        {
            WorkspaceRoot = "/tmp/rust-project",
            TimeoutSeconds = 60,
            Jobs = 4
        };

        // Create temp directory for test
        Directory.CreateDirectory(config.WorkspaceRoot);
        File.WriteAllText(Path.Combine(config.WorkspaceRoot, "Cargo.toml"), "[package]\nname = \"test\"\nversion = \"0.1.0\"\nedition = \"2021\"");

        try
        {
            var result = await adapter.ValidateConfigurationAsync(config);
            result.IsValid.Should().BeTrue();
        }
        finally
        {
            Directory.Delete(config.WorkspaceRoot, true);
        }
    }

    [Fact]
    public async Task ValidateConfiguration_MissingWorkspace_ReturnsInvalid()
    {
        var adapter = new CargoMutantsAdapter();
        var config = new CargoMutantsConfiguration
        {
            WorkspaceRoot = "",
            TimeoutSeconds = 60
        };

        var result = await adapter.ValidateConfigurationAsync(config);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.Contains("WorkspaceRoot"));
    }

    [Fact]
    public async Task ValidateConfiguration_NonExistentWorkspace_ReturnsInvalid()
    {
        var adapter = new CargoMutantsAdapter();
        var config = new CargoMutantsConfiguration
        {
            WorkspaceRoot = "/nonexistent/path",
            TimeoutSeconds = 60
        };

        var result = await adapter.ValidateConfigurationAsync(config);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.Contains("does not exist"));
    }

    [Fact]
    public async Task ValidateConfiguration_WorkspaceWithoutCargoToml_ReturnsInvalid()
    {
        var adapter = new CargoMutantsAdapter();
        var config = new CargoMutantsConfiguration
        {
            WorkspaceRoot = "/tmp/empty",
            TimeoutSeconds = 60
        };

        Directory.CreateDirectory(config.WorkspaceRoot);
        try
        {
            var result = await adapter.ValidateConfigurationAsync(config);
            result.IsValid.Should().BeFalse();
            result.Errors.Should().Contain(e => e.Contains("Cargo.toml"));
        }
        finally
        {
            Directory.Delete(config.WorkspaceRoot, true);
        }
    }

    [Fact]
    public async Task ValidateConfiguration_ExcludedCrates_Respected()
    {
        var adapter = new CargoMutantsAdapter();
        var config = new CargoMutantsConfiguration
        {
            WorkspaceRoot = "/tmp/rust-project",
            TimeoutSeconds = 60,
            ExcludeCrates = new List<string> { "verified-crate", "proc-macro" }
        };

        Directory.CreateDirectory(config.WorkspaceRoot);
        File.WriteAllText(Path.Combine(config.WorkspaceRoot, "Cargo.toml"), "[workspace]\nmembers = []");

        try
        {
            var result = await adapter.ValidateConfigurationAsync(config);
            result.IsValid.Should().BeTrue();
            config.ExcludeCrates.Should().Contain("verified-crate");
            config.ExcludeCrates.Should().Contain("proc-macro");
        }
        finally
        {
            Directory.Delete(config.WorkspaceRoot, true);
        }
    }
}

public class CargoMutantsConfigurationTests
{
    [Fact]
    public void Validate_ValidConfig_ReturnsValid()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "cargo-mutants-test-" + Guid.NewGuid());
        var config = new CargoMutantsConfiguration
        {
            WorkspaceRoot = tempDir,
            TimeoutSeconds = 60,
            Jobs = 4
        };

        Directory.CreateDirectory(config.WorkspaceRoot);
        File.WriteAllText(Path.Combine(config.WorkspaceRoot, "Cargo.toml"), "[package]\nname = \"test\"");

        try
        {
            var result = config.Validate();
            result.IsValid.Should().BeTrue();
        }
        finally
        {
            Directory.Delete(config.WorkspaceRoot, true);
        }
    }

    [Fact]
    public void Validate_InvalidJobs_ReturnsInvalid()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "cargo-mutants-test-" + Guid.NewGuid());
        var config = new CargoMutantsConfiguration
        {
            WorkspaceRoot = tempDir,
            TimeoutSeconds = 60,
            Jobs = 0
        };

        Directory.CreateDirectory(config.WorkspaceRoot);
        File.WriteAllText(Path.Combine(config.WorkspaceRoot, "Cargo.toml"), "[package]\nname = \"test\"");

        try
        {
            var result = config.Validate();
            result.IsValid.Should().BeFalse();
            result.Errors.Should().Contain(e => e.Contains("Jobs"));
        }
        finally
        {
            Directory.Delete(config.WorkspaceRoot, true);
        }
    }
}
