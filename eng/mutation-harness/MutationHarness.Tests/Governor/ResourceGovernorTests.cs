using FluentAssertions;
using MutationHarness.Governor;
using MutationHarness.Config;
using Xunit;

namespace MutationHarness.Tests.Governor;

public class ResourceGovernorTests
{
    [Fact]
    public void CheckMemory_WithinLimit_ReturnsTrue()
    {
        var budget = new ResourceBudget { MaxMemoryMB = 16384 };
        var governor = new ResourceGovernor(budget);

        var result = governor.CheckMemory();
        result.Should().BeTrue();
    }

    [Fact]
    public void CheckDisk_WithinLimit_ReturnsTrue()
    {
        var budget = new ResourceBudget { MaxDiskMB = 1024 };
        var governor = new ResourceGovernor(budget);

        var tempDir = Path.Combine(Path.GetTempPath(), "mutation-test-disk-" + Guid.NewGuid());
        Directory.CreateDirectory(tempDir);
        // Create a small file
        File.WriteAllText(Path.Combine(tempDir, "test.txt"), "small content");

        try
        {
            var result = governor.CheckDisk(tempDir);
            result.Should().BeTrue();
        }
        finally
        {
            Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public void CheckTime_WithinLimit_ReturnsTrue()
    {
        var budget = new ResourceBudget { MaxWallClockMinutes = 60 };
        var governor = new ResourceGovernor(budget);

        var result = governor.CheckTime();
        result.Should().BeTrue();
    }

    [Fact]
    public void TryAcquireConcurrencySlot_WithinLimit_ReturnsTrue()
    {
        var budget = new ResourceBudget { MaxConcurrency = 4 };
        var governor = new ResourceGovernor(budget);

        var result1 = governor.TryAcquireConcurrencySlot();
        var result2 = governor.TryAcquireConcurrencySlot();
        var result3 = governor.TryAcquireConcurrencySlot();
        var result4 = governor.TryAcquireConcurrencySlot();

        result1.Should().BeTrue();
        result2.Should().BeTrue();
        result3.Should().BeTrue();
        result4.Should().BeTrue();
        governor.CurrentConcurrency.Should().Be(4);
    }

    [Fact]
    public void TryAcquireConcurrencySlot_ExceedsLimit_ReturnsFalse()
    {
        var budget = new ResourceBudget { MaxConcurrency = 2 };
        var governor = new ResourceGovernor(budget);

        governor.TryAcquireConcurrencySlot().Should().BeTrue();
        governor.TryAcquireConcurrencySlot().Should().BeTrue();
        governor.TryAcquireConcurrencySlot().Should().BeFalse();
    }

    [Fact]
    public void ReleaseConcurrencySlot_DecrementsCounter()
    {
        var budget = new ResourceBudget { MaxConcurrency = 4 };
        var governor = new ResourceGovernor(budget);

        governor.TryAcquireConcurrencySlot();
        governor.TryAcquireConcurrencySlot();
        governor.CurrentConcurrency.Should().Be(2);

        governor.ReleaseConcurrencySlot();
        governor.CurrentConcurrency.Should().Be(1);

        governor.ReleaseConcurrencySlot();
        governor.CurrentConcurrency.Should().Be(0);
    }

    [Fact]
    public void ReleaseConcurrencySlot_BelowZero_ClampsToZero()
    {
        var budget = new ResourceBudget { MaxConcurrency = 4 };
        var governor = new ResourceGovernor(budget);

        governor.ReleaseConcurrencySlot();
        governor.CurrentConcurrency.Should().Be(0);
    }

    [Fact]
    public void ValidateAll_AllWithinLimits_ReturnsValid()
    {
        var budget = new ResourceBudget
        {
            MaxMemoryMB = 16384,
            MaxDiskMB = 1024,
            MaxWallClockMinutes = 60,
            MaxConcurrency = 4
        };
        var governor = new ResourceGovernor(budget);

        var tempDir = Path.Combine(Path.GetTempPath(), "mutation-test-" + Guid.NewGuid());
        Directory.CreateDirectory(tempDir);

        try
        {
            governor.TryAcquireConcurrencySlot();
            var result = governor.ValidateAll(tempDir);
            result.IsValid.Should().BeTrue();
        }
        finally
        {
            Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public void ElapsedTime_IncreasesOverTime()
    {
        var budget = new ResourceBudget();
        var governor = new ResourceGovernor(budget);

        var time1 = governor.ElapsedTime;
        Thread.Sleep(10);
        var time2 = governor.ElapsedTime;

        time2.Should().BeGreaterThan(time1);
    }
}