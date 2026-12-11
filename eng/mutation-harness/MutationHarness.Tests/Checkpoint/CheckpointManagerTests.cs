using System;
using FluentAssertions;
using MutationHarness.Checkpoint;
using MutationHarness.Config;
using CheckpointType = MutationHarness.Checkpoint.Checkpoint;
using Xunit;

namespace MutationHarness.Tests.Checkpoint;

public class CheckpointTests
{
    [Fact]
    public void ComputeHash_ProducesConsistentHash()
    {
        var checkpoint = new CheckpointType
        {
            CampaignId = "MUT-TEST-001",
            ProjectId = "TEST",
            ConfigurationHash = "sha256:abc123",
            SourceRevision = "a1b2c3d4e5f6a1b2c3d4e5f6a1b2c3d4e5f6a1b2",
            Tool = "Stryker.NET",
            ToolVersion = "4.2.0",
            State = new CampaignState
            {
                Phase = "mutation-execution",
                CurrentShard = 1,
                TotalShards = 4,
                MutantsProcessed = 100,
                MutantsKilled = 60,
                MutantsSurvived = 30
            }
        };

        var hash1 = checkpoint.ComputeHash();
        var hash2 = checkpoint.ComputeHash();

        hash1.Should().Be(hash2);
        hash1.Length.Should().Be(64); // 64 hex chars
    }

    [Fact]
    public void ValidateIntegrity_ValidCheckpoint_ReturnsTrue()
    {
        var checkpoint = new CheckpointType
        {
            CampaignId = "MUT-TEST-001",
            ProjectId = "TEST",
            ConfigurationHash = "sha256:abc123",
            SourceRevision = "a1b2c3d4e5f6a1b2c3d4e5f6a1b2c3d4e5f6a1b2",
            Tool = "Stryker.NET",
            ToolVersion = "4.2.0",
            State = new CampaignState { Phase = "mutation-execution" }
        };

        checkpoint.CheckpointHash = checkpoint.ComputeHash();

        checkpoint.ValidateIntegrity().Should().BeTrue();
    }

    [Fact]
    public void ValidateIntegrity_TamperedCheckpoint_ReturnsFalse()
    {
        var checkpoint = new CheckpointType
        {
            CampaignId = "MUT-TEST-001",
            ProjectId = "TEST",
            ConfigurationHash = "sha256:abc123",
            SourceRevision = "a1b2c3d4e5f6a1b2c3d4e5f6a1b2c3d4e5f6a1b2",
            Tool = "Stryker.NET",
            ToolVersion = "4.2.0",
            State = new CampaignState { Phase = "mutation-execution" }
        };

        checkpoint.CheckpointHash = checkpoint.ComputeHash();

        // Tamper with the checkpoint
        checkpoint.CampaignId = "MUT-TAMPERED";

        checkpoint.ValidateIntegrity().Should().BeFalse();
    }

    [Fact]
    public void PartialResults_SerializesCorrectly()
    {
        var partial = new PartialResults
        {
            Population = new PopulationSnapshot
            {
                TotalGenerated = 100,
                Killed = 60,
                Survived = 30,
                TimedOut = 5,
                NoCoverage = 3,
                CompileError = 2
            },
            MutantResults = new List<MutantResultSnapshot>
            {
                new() { MutantId = "M1", Outcome = "Killed", Test = "Test1", DurationMs = 100 },
                new() { MutantId = "M2", Outcome = "Survived", Test = "Test2", DurationMs = 200 }
            }
        };

        var json = System.Text.Json.JsonSerializer.Serialize(partial, new System.Text.Json.JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase
        });

        json.Should().Contain("totalGenerated");
        json.Should().Contain("killed");
        json.Should().Contain("mutantResults");
    }
}

public class CheckpointManagerTests
{
    [Fact]
    public async Task CreateCheckpoint_ValidState_CreatesCheckpoint()
    {
        var manager = new CheckpointManager();
        var tempDir = Path.Combine(Path.GetTempPath(), "mutation-checkpoint-test-" + Guid.NewGuid());
        var config = new CampaignConfiguration
        {
            CampaignId = "MUT-TEST-001",
            ProjectId = "TEST",
            RepositoryRoot = tempDir
        };

        Directory.CreateDirectory(config.RepositoryRoot);
        Directory.CreateDirectory(Path.Combine(config.RepositoryRoot, ".git"));

        try
        {
            var state = new CampaignState
            {
                Phase = "mutation-execution",
                CurrentShard = 1,
                TotalShards = 4,
                MutantsProcessed = 50
            };

            var checkpoint = await manager.CreateCheckpointAsync(config, state);

            checkpoint.CampaignId.Should().Be("MUT-TEST-001");
            checkpoint.ProjectId.Should().Be("TEST");
            checkpoint.State.CurrentShard.Should().Be(1);
            checkpoint.CheckpointHash.Should().NotBeNullOrEmpty();
            checkpoint.ValidateIntegrity().Should().BeTrue();

            File.Exists(checkpoint.CheckpointHash).Should().BeFalse(); // Hash is not a path
            File.Exists(manager.GetCheckpointPath(config)).Should().BeTrue();
        }
        finally
        {
            Directory.Delete(config.RepositoryRoot, true);
        }
    }

    [Fact]
    public async Task ValidateCheckpoint_ValidCheckpoint_ReturnsTrue()
    {
        var manager = new CheckpointManager();
        var config = new CampaignConfiguration
        {
            CampaignId = "MUT-TEST-001",
            ProjectId = "TEST",
            RepositoryRoot = Path.Combine(Path.GetTempPath(), "mutation-checkpoint-test-" + Guid.NewGuid())
        };

        Directory.CreateDirectory(config.RepositoryRoot);
        Directory.CreateDirectory(Path.Combine(config.RepositoryRoot, ".git"));

        try
        {
            var state = new CampaignState { Phase = "mutation-execution" };
            var checkpoint = await manager.CreateCheckpointAsync(config, state);

            var result = await manager.ValidateCheckpointAsync(manager.GetCheckpointPath(config));
            result.Should().BeTrue();
        }
        finally
        {
            Directory.Delete(config.RepositoryRoot, true);
        }
    }

    [Fact]
    public async Task ValidateCheckpoint_NonExistentFile_ReturnsFalse()
    {
        var manager = new CheckpointManager();

        var result = await manager.ValidateCheckpointAsync("/nonexistent/checkpoint.json");
        result.Should().BeFalse();
    }

    [Fact]
    public async Task ValidateCheckpoint_CorruptedCheckpoint_ReturnsFalse()
    {
        var manager = new CheckpointManager();
        var config = new CampaignConfiguration
        {
            CampaignId = "MUT-TEST-001",
            ProjectId = "TEST",
            RepositoryRoot = Path.Combine(Path.GetTempPath(), "mutation-checkpoint-test-" + Guid.NewGuid())
        };

        Directory.CreateDirectory(config.RepositoryRoot);
        Directory.CreateDirectory(Path.Combine(config.RepositoryRoot, ".git"));

        try
        {
            var state = new CampaignState { Phase = "mutation-execution" };
            await manager.CreateCheckpointAsync(config, state);

            // Corrupt the checkpoint file
            var checkpointPath = manager.GetCheckpointPath(config);
            File.WriteAllText(checkpointPath, "{ invalid json }");

            var result = await manager.ValidateCheckpointAsync(checkpointPath);
            result.Should().BeFalse();
        }
        finally
        {
            Directory.Delete(config.RepositoryRoot, true);
        }
    }

    [Fact]
    public async Task LoadCheckpoint_ValidCheckpoint_ReturnsCheckpoint()
    {
        var manager = new CheckpointManager();
        var config = new CampaignConfiguration
        {
            CampaignId = "MUT-TEST-001",
            ProjectId = "TEST",
            RepositoryRoot = Path.Combine(Path.GetTempPath(), "mutation-checkpoint-test-" + Guid.NewGuid())
        };

        Directory.CreateDirectory(config.RepositoryRoot);
        Directory.CreateDirectory(Path.Combine(config.RepositoryRoot, ".git"));

        try
        {
            var state = new CampaignState
            {
                Phase = "mutation-execution",
                CurrentShard = 2,
                MutantsProcessed = 100
            };
            await manager.CreateCheckpointAsync(config, state);

            var loaded = await manager.LoadCheckpointAsync(manager.GetCheckpointPath(config));

            loaded.Should().NotBeNull();
            loaded!.CampaignId.Should().Be("MUT-TEST-001");
            loaded.State.CurrentShard.Should().Be(2);
            loaded.State.MutantsProcessed.Should().Be(100);
        }
        finally
        {
            Directory.Delete(config.RepositoryRoot, true);
        }
    }

    [Fact]
    public async Task ValidateResumeCompatibility_SameConfig_ReturnsCanResume()
    {
        var manager = new CheckpointManager();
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
            RepositoryRoot = Path.Combine(Path.GetTempPath(), "mutation-checkpoint-test-" + Guid.NewGuid())
        };

        Directory.CreateDirectory(config.RepositoryRoot);
        Directory.CreateDirectory(Path.Combine(config.RepositoryRoot, ".git"));

        // Initialize git repo for commit verification
        await RunGitInitAsync(config.RepositoryRoot);

        try
        {
            var state = new CampaignState { Phase = "mutation-execution" };
            var checkpoint = await manager.CreateCheckpointAsync(config, state);

            var result = await manager.ValidateResumeCompatibilityAsync(checkpoint, config);

            result.CanResume.Should().BeTrue();
            result.Errors.Should().BeEmpty();
        }
        finally
        {
            CleanupGitDirectory(config.RepositoryRoot);
        }
    }

    [Fact]
    public async Task ValidateResumeCompatibility_DifferentConfig_ReturnsCannotResume()
    {
        var manager = new CheckpointManager();

        var config1 = new CampaignConfiguration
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
            RepositoryRoot = Path.Combine(Path.GetTempPath(), "mutation-checkpoint-test-" + Guid.NewGuid())
        };

        var config2 = new CampaignConfiguration
        {
            CampaignId = "MUT-TEST-002", // Different campaign ID
            ProjectId = "TEST",
            BaseCommit = "a1b2c3d4e5f6a1b2c3d4e5f6a1b2c3d4e5f6a1b2",
            TargetBranch = "main",
            CandidateBranch = "governance/tqes-v1.0.0-adoption",
            MutationTool = MutationTool.StrykerDotNet,
            ToolVersion = "4.2.0",
            ProductionScope = new List<string> { "src" },
            TestScope = new List<string> { "tests" },
            RepositoryRoot = Path.Combine(Path.GetTempPath(), "mutation-checkpoint-test-" + Guid.NewGuid())
        };

        Directory.CreateDirectory(config1.RepositoryRoot);
        Directory.CreateDirectory(Path.Combine(config1.RepositoryRoot, ".git"));
        await RunGitInitAsync(config1.RepositoryRoot);

        try
        {
            var state = new CampaignState { Phase = "mutation-execution" };
            var checkpoint = await manager.CreateCheckpointAsync(config1, state);

            var result = await manager.ValidateResumeCompatibilityAsync(checkpoint, config2);

            result.CanResume.Should().BeFalse();
            result.Errors.Should().Contain(e => e.Contains("Campaign ID mismatch"));
        }
        finally
        {
            CleanupGitDirectory(config1.RepositoryRoot);
        }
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

        // Create a commit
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
