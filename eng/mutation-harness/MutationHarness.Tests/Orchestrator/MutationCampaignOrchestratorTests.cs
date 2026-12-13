using System;
using FluentAssertions;
using MutationHarness.Config;
using MutationHarness.Orchestrator;
using Xunit;

namespace MutationHarness.Tests.Orchestrator;

public class CampaignConfigurationTests
{
    [Fact]
    public void Validate_ValidConfig_ReturnsValid()
    {
        var config = new CampaignConfiguration
        {
            CampaignId = "MUT-TEST-001",
            ProjectId = "TEST",
            BaseCommit = "a1b2c3d4e5f6a1b2c3d4e5f6a1b2c3d4e5f6a1b2",
            TargetBranch = "main",
            CandidateBranch = "governance/tqes-v1.0.0-adoption",
            MutationTool = MutationTool.StrykerDotNet,
            ToolVersion = "4.2.0",
            ProductionScope = new List<string> { "src" },
            TestScope = new List<string> { "tests" },
            RepositoryRoot = Path.Combine(Path.GetTempPath(), "mutation-orchestrator-test-" + Guid.NewGuid()),
            ResourceBudget = new ResourceBudget { MaxMemoryMB = 8192, MaxDiskMB = 30720 }
        };

        Directory.CreateDirectory(config.RepositoryRoot);
        // Create a git repo
        var gitDir = Path.Combine(config.RepositoryRoot, ".git");
        Directory.CreateDirectory(gitDir);

        try
        {
            var result = config.Validate();
            result.IsValid.Should().BeTrue();
        }
        finally
        {
            Directory.Delete(config.RepositoryRoot, true);
        }
    }

    [Fact]
    public void Validate_MissingCampaignId_ReturnsInvalid()
    {
        var config = new CampaignConfiguration
        {
            ProjectId = "TEST",
            BaseCommit = "a1b2c3d4e5f6a1b2c3d4e5f6a1b2c3d4e5f6a1b2",
            TargetBranch = "main",
            CandidateBranch = "governance/tqes-v1.0.0-adoption",
            MutationTool = MutationTool.StrykerDotNet,
            ProductionScope = new List<string> { "src" },
            TestScope = new List<string> { "tests" },
            RepositoryRoot = Path.Combine(Path.GetTempPath(), "mutation-orchestrator-test-" + Guid.NewGuid())
        };

        Directory.CreateDirectory(config.RepositoryRoot);
        Directory.CreateDirectory(Path.Combine(config.RepositoryRoot, ".git"));

        try
        {
            var result = config.Validate();
            result.IsValid.Should().BeFalse();
            result.Errors.Should().Contain(e => e.Contains("CampaignId"));
        }
        finally
        {
            Directory.Delete(config.RepositoryRoot, true);
        }
    }

    [Fact]
    public void Validate_InvalidBaseCommit_ReturnsInvalid()
    {
        var config = new CampaignConfiguration
        {
            CampaignId = "MUT-TEST-001",
            ProjectId = "TEST",
            BaseCommit = "invalid",
            TargetBranch = "main",
            CandidateBranch = "governance/tqes-v1.0.0-adoption",
            MutationTool = MutationTool.StrykerDotNet,
            ProductionScope = new List<string> { "src" },
            TestScope = new List<string> { "tests" },
            RepositoryRoot = Path.Combine(Path.GetTempPath(), "mutation-orchestrator-test-" + Guid.NewGuid())
        };

        Directory.CreateDirectory(config.RepositoryRoot);
        Directory.CreateDirectory(Path.Combine(config.RepositoryRoot, ".git"));

        try
        {
            var result = config.Validate();
            result.IsValid.Should().BeFalse();
            result.Errors.Should().Contain(e => e.Contains("BaseCommit"));
        }
        finally
        {
            Directory.Delete(config.RepositoryRoot, true);
        }
    }

    [Fact]
    public void Validate_EmptyProductionScope_ReturnsInvalid()
    {
        var config = new CampaignConfiguration
        {
            CampaignId = "MUT-TEST-001",
            ProjectId = "TEST",
            BaseCommit = "a1b2c3d4e5f6a1b2c3d4e5f6a1b2c3d4e5f6a1b2",
            TargetBranch = "main",
            CandidateBranch = "governance/tqes-v1.0.0-adoption",
            MutationTool = MutationTool.StrykerDotNet,
            ProductionScope = new List<string>(),
            TestScope = new List<string> { "tests" },
            RepositoryRoot = Path.Combine(Path.GetTempPath(), "mutation-orchestrator-test-" + Guid.NewGuid())
        };

        Directory.CreateDirectory(config.RepositoryRoot);
        Directory.CreateDirectory(Path.Combine(config.RepositoryRoot, ".git"));

        try
        {
            var result = config.Validate();
            result.IsValid.Should().BeFalse();
            result.Errors.Should().Contain(e => e.Contains("ProductionScope"));
        }
        finally
        {
            Directory.Delete(config.RepositoryRoot, true);
        }
    }

    [Fact]
    public void ComputeConfigHash_ProducesConsistentHash()
    {
        var config = new CampaignConfiguration
        {
            CampaignId = "MUT-TEST-001",
            ProjectId = "TEST",
            BaseCommit = "a1b2c3d4e5f6a1b2c3d4e5f6a1b2c3d4e5f6a1b2",
            TargetBranch = "main",
            CandidateBranch = "governance/tqes-v1.0.0-adoption",
            MutationTool = MutationTool.StrykerDotNet,
            ToolVersion = "4.2.0",
            ProductionScope = new List<string> { "src" },
            TestScope = new List<string> { "tests" },
            Concurrency = 4,
            TimeoutMs = 60000
        };

        var hash1 = config.ComputeConfigHash();
        var hash2 = config.ComputeConfigHash();

        hash1.Should().Be(hash2);
        hash1.Should().StartWith("sha256:");
        hash1.Length.Should().Be(64 + 7); // "sha256:" + 64 hex chars
    }

    [Fact]
    public void ComputeConfigHash_DifferentConfigProducesDifferentHash()
    {
        var config1 = new CampaignConfiguration
        {
            ProjectId = "TEST1",
            BaseCommit = "a1b2c3d4e5f6a1b2c3d4e5f6a1b2c3d4e5f6a1b2",
            TargetBranch = "main",
            CandidateBranch = "governance/tqes-v1.0.0-adoption",
            MutationTool = MutationTool.StrykerDotNet,
            ProductionScope = new List<string> { "src" },
            TestScope = new List<string> { "tests" }
        };

        var config2 = new CampaignConfiguration
        {
            ProjectId = "TEST2", // Different project
            BaseCommit = "a1b2c3d4e5f6a1b2c3d4e5f6a1b2c3d4e5f6a1b2",
            TargetBranch = "main",
            CandidateBranch = "governance/tqes-v1.0.0-adoption",
            MutationTool = MutationTool.StrykerDotNet,
            ProductionScope = new List<string> { "src" },
            TestScope = new List<string> { "tests" }
        };

        var hash1 = config1.ComputeConfigHash();
        var hash2 = config2.ComputeConfigHash();

        hash1.Should().NotBe(hash2);
    }

    [Fact]
    public void CreateTemplate_GeneratesValidTemplate()
    {
        var config = new ConfigurationManager().CreateTemplate("TEST", "/tmp/repo", MutationTool.StrykerDotNet);

        config.ProjectId.Should().Be("TEST");
        config.MutationTool.Should().Be(MutationTool.StrykerDotNet);
        config.ToolVersion.Should().Be("4.2.0");
        config.CandidateBranch.Should().Be("governance/tqes-v1.0.0-adoption");
        config.TargetBranch.Should().Be("main");
        config.ProductionScope.Should().Contain("src");
        config.TestScope.Should().Contain("tests");
        config.ResourceBudget.MaxMemoryMB.Should().Be(8192);
    }
}

public class ResourceBudgetTests
{
    [Fact]
    public void Validate_ValidBudget_ReturnsValid()
    {
        var budget = new ResourceBudget
        {
            MaxMemoryMB = 8192,
            MaxDiskMB = 30720,
            MaxWallClockMinutes = 480,
            MaxConcurrency = 4
        };

        var result = budget.Validate();
        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public void Validate_MemoryTooLow_ReturnsInvalid()
    {
        var budget = new ResourceBudget
        {
            MaxMemoryMB = 256,
            MaxDiskMB = 30720
        };

        var result = budget.Validate();
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.Contains("MaxMemoryMB"));
    }

    [Fact]
    public void ForProjectSize_ReturnsCorrectBudgets()
    {
        var small = ResourceBudget.ForProjectSize(ProjectSize.Small);
        small.MaxMemoryMB.Should().Be(4096);
        small.MaxConcurrency.Should().Be(2);

        var medium = ResourceBudget.ForProjectSize(ProjectSize.Medium);
        medium.MaxMemoryMB.Should().Be(8192);
        medium.MaxConcurrency.Should().Be(4);

        var large = ResourceBudget.ForProjectSize(ProjectSize.Large);
        large.MaxMemoryMB.Should().Be(16384);
        large.MaxConcurrency.Should().Be(4);

        var veryLarge = ResourceBudget.ForProjectSize(ProjectSize.VeryLarge);
        veryLarge.MaxMemoryMB.Should().Be(16384);
        veryLarge.MaxDiskMB.Should().Be(61440);
    }
}
