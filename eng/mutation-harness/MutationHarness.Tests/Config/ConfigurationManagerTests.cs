using FluentAssertions;
using MutationHarness.Config;
using Xunit;

namespace MutationHarness.Tests.Config;

public class ConfigurationManagerTests
{
    [Fact]
    public async Task LoadAsync_ValidConfig_ReturnsConfig()
    {
        var manager = new ConfigurationManager();
        var tempFile = Path.GetTempFileName();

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
            RepositoryRoot = Path.Combine(Path.GetTempPath(), "mutation-config-test-" + Guid.NewGuid())
        };

        var json = System.Text.Json.JsonSerializer.Serialize(config, new System.Text.Json.JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase
        });

        await File.WriteAllTextAsync(tempFile, json);

        try
        {
            Directory.CreateDirectory(config.RepositoryRoot);
            Directory.CreateDirectory(Path.Combine(config.RepositoryRoot, ".git"));

            var loaded = await manager.LoadAsync(tempFile);

            loaded.CampaignId.Should().Be("MUT-TEST-001");
            loaded.ProjectId.Should().Be("TEST");
            loaded.MutationTool.Should().Be(MutationTool.StrykerDotNet);
        }
        finally
        {
            File.Delete(tempFile);
            Directory.Delete(config.RepositoryRoot, true);
        }
    }

    [Fact]
    public async Task LoadAsync_InvalidSchema_ThrowsValidationException()
    {
        var manager = new ConfigurationManager();
        var tempFile = Path.GetTempFileName();

        // Missing required fields
        var json = "{}";
        await File.WriteAllTextAsync(tempFile, json);

        try
        {
            var act = async () => await manager.LoadAsync(tempFile);
            await act.Should().ThrowAsync<InvalidOperationException>()
                .WithMessage("*CampaignId*");
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public async Task ValidateAsync_ValidConfig_ReturnsValid()
    {
        var manager = new ConfigurationManager();
        var tempDir = Path.Combine(Path.GetTempPath(), "mutation-config-test-" + Guid.NewGuid());
        var config = new CampaignConfiguration
        {
            CampaignId = "MUT-TEST-001",
            ProjectId = "TEST",
            TargetBranch = "main",
            CandidateBranch = "governance/tqes-v1.0.0-adoption",
            MutationTool = MutationTool.DefectiveVariants, // Use tool that doesn't require external dependency
            ToolVersion = "1.0.0",
            ProductionScope = new List<string> { "src" },
            TestScope = new List<string> { "tests" },
            RepositoryRoot = tempDir
        };

        Directory.CreateDirectory(config.RepositoryRoot);
        Directory.CreateDirectory(Path.Combine(config.RepositoryRoot, ".git"));

        // Initialize git repo
        await RunGitInitAsync(config.RepositoryRoot);

        // Get the actual commit SHA and branch from the git repo
        var actualCommit = await GetCurrentCommitAsync(config.RepositoryRoot);
        config.BaseCommit = actualCommit;
        var actualBranch = await GetCurrentBranchAsync(config.RepositoryRoot);
        config.TargetBranch = actualBranch;

        try
        {
            var result = await manager.ValidateAsync(config);
            // Note: This may fail due to tool not being installed, but config validation should pass
            result.IsValid.Should().BeTrue(); // Config itself is valid
        }
        finally
        {
            CleanupGitDirectory(config.RepositoryRoot);
        }
    }

    private async Task<string> GetCurrentBranchAsync(string repoRoot)
    {
        var process = new System.Diagnostics.Process
        {
            StartInfo = new System.Diagnostics.ProcessStartInfo
            {
                FileName = "git",
                Arguments = "branch --show-current",
                WorkingDirectory = repoRoot,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            }
        };

        process.Start();
        var output = await process.StandardOutput.ReadToEndAsync();
        await process.WaitForExitAsync();

        return output.Trim();
    }

    private async Task<string> GetCurrentCommitAsync(string repoRoot)
    {
        var process = new System.Diagnostics.Process
        {
            StartInfo = new System.Diagnostics.ProcessStartInfo
            {
                FileName = "git",
                Arguments = "rev-parse HEAD",
                WorkingDirectory = repoRoot,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            }
        };

        process.Start();
        var output = await process.StandardOutput.ReadToEndAsync();
        await process.WaitForExitAsync();

        return output.Trim();
    }

    private void CleanupGitDirectory(string path)
    {
        if (!Directory.Exists(path)) return;

        // Make all files writable (git objects are read-only)
        foreach (var file in Directory.GetFiles(path, "*", SearchOption.AllDirectories))
        {
            try
            {
                var attributes = File.GetAttributes(file);
                if ((attributes & FileAttributes.ReadOnly) == FileAttributes.ReadOnly)
                {
                    File.SetAttributes(file, attributes & ~FileAttributes.ReadOnly);
                }
            }
            catch { }
        }

        // Also make the directory itself writable
        try
        {
            var dirInfo = new DirectoryInfo(path);
            dirInfo.Attributes &= ~FileAttributes.ReadOnly;
        }
        catch { }

        Directory.Delete(path, true);
    }

    [Fact]
    public async Task ValidateAsync_MissingRequiredField_ReturnsInvalid()
    {
        var manager = new ConfigurationManager();
        var config = new CampaignConfiguration
        {
            // Missing CampaignId
            ProjectId = "TEST",
            BaseCommit = "a1b2c3d4e5f6a1b2c3d4e5f6a1b2c3d4e5f6a1b2",
            TargetBranch = "main",
            CandidateBranch = "governance/tqes-v1.0.0-adoption",
            MutationTool = MutationTool.StrykerDotNet,
            ProductionScope = new List<string> { "src" },
            TestScope = new List<string> { "tests" },
            RepositoryRoot = "/tmp/test-repo"
        };

        var result = await manager.ValidateAsync(config);
        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.Contains("CampaignId"));
    }

    [Fact]
    public void ComputeConfigHash_ValidConfig_ReturnsConsistentHash()
    {
        var manager = new ConfigurationManager();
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

        var hash1 = manager.ComputeConfigHash(config);
        var hash2 = manager.ComputeConfigHash(config);

        hash1.Should().Be(hash2);
        hash1.Should().StartWith("sha256:");
    }

    private async Task RunGitInitAsync(string repoRoot)
    {
        var process = new System.Diagnostics.Process
        {
            StartInfo = new System.Diagnostics.ProcessStartInfo
            {
                FileName = "git",
                Arguments = "init",
                WorkingDirectory = repoRoot,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            }
        };
        process.Start();
        await process.WaitForExitAsync();

        process = new System.Diagnostics.Process
        {
            StartInfo = new System.Diagnostics.ProcessStartInfo
            {
                FileName = "git",
                Arguments = "config user.email \"test@test.com\"",
                WorkingDirectory = repoRoot,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            }
        };
        process.Start();
        await process.WaitForExitAsync();

        process = new System.Diagnostics.Process
        {
            StartInfo = new System.Diagnostics.ProcessStartInfo
            {
                FileName = "git",
                Arguments = "config user.name \"Test\"",
                WorkingDirectory = repoRoot,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            }
        };
        process.Start();
        await process.WaitForExitAsync();

        File.WriteAllText(Path.Combine(repoRoot, "README.md"), "# Test");
        process = new System.Diagnostics.Process
        {
            StartInfo = new System.Diagnostics.ProcessStartInfo
            {
                FileName = "git",
                Arguments = "add .",
                WorkingDirectory = repoRoot,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            }
        };
        process.Start();
        await process.WaitForExitAsync();

        process = new System.Diagnostics.Process
        {
            StartInfo = new System.Diagnostics.ProcessStartInfo
            {
                FileName = "git",
                Arguments = "commit -m \"Initial\"",
                WorkingDirectory = repoRoot,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            }
        };
        process.Start();
        await process.WaitForExitAsync();
    }
}
