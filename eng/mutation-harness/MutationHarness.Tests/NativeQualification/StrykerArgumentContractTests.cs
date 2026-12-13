using System.Reflection;
using FluentAssertions;
using MutationHarness.Adapters.StrykerDotNet;
using Xunit;

namespace MutationHarness.Tests.NativeQualification;

/// <summary>
/// Pins the Stryker.NET CLI contract.
///
/// Phase B found that the adapter emitted switches the engine rejects
/// (--output, --excluded-mutations, --log-level, --max-concurrent-test-runners,
/// --timeout-ms, --diagnostics), so no native campaign could ever have started.
/// These tests fail if any unsupported switch is reintroduced.
/// </summary>
public sealed class StrykerArgumentContractTests
{
    private static string InvokeBuild(StrykerConfiguration config)
    {
        var method = typeof(StrykerDotNetAdapter)
            .GetMethod("BuildStrykerArguments", BindingFlags.NonPublic | BindingFlags.Instance)
            ?? throw new InvalidOperationException("BuildStrykerArguments not found");

        var adapter = new StrykerDotNetAdapter();
        return (string)method.Invoke(adapter, new object[] { config })!;
    }

    /// <summary>Switches verified as accepted by Stryker.NET 4.2.0.</summary>
    private static readonly string[] AllowedSwitches =
    {
        "stryker", "--config-file", "--mutation-level", "--reporter",
        "--break-on-initial-test-failure", "--baseline", "--since"
    };

    private static readonly string[] ForbiddenSwitches =
    {
        "--output", "--excluded-mutations", "--log-level",
        "--max-concurrent-test-runners", "--timeout-ms", "--diagnostics"
    };

    private static StrykerConfiguration Config() => new()
    {
        ProjectPath = "src/App/App.csproj",
        TestProjects = new List<string> { "tests/App.Tests/App.Tests.csproj" },
        ConfigFilePath = "stryker-config.json",
        WorkingDirectory = "/tmp/fixture",
        Reporters = new List<string> { "json", "markdown" },
        BreakOnInitialTestFailure = true,
        // Emit values that previously produced the unsupported switches.
        ExcludedMutations = new List<string> { "ArithmeticOperator" },
        MaxConcurrentTestRunners = 2,
        TimeoutMs = 30000,
        OutputDirectory = "mutation-reports",
        Diagnostics = true,
        Baseline = true
    };

    [Fact]
    public void EmitsNoSwitchTheEngineRejects()
    {
        var args = InvokeBuild(Config());

        foreach (var forbidden in ForbiddenSwitches)
        {
            args.Should().NotContain(forbidden,
                $"Stryker.NET 4.2.0 rejects '{forbidden}'; emitting it makes every native campaign fail before it starts");
        }
    }

    [Fact]
    public void CarriesProjectSettingsThroughTheConfigFile()
    {
        var config = Config();
        var args = InvokeBuild(config);

        // Settings moved into the config file are no longer passed as switches.
        args.Should().Contain("--config-file");
        args.Should().Contain(config.ConfigFilePath);

        // but the supported selection switches remain for ad-hoc use.
        args.Should().Contain("--reporter");
    }

    [Fact]
    public void ReproducesTheAllowedSwitchSet()
    {
        var args = InvokeBuild(Config());
        var switches = args.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(t => t.StartsWith("--", StringComparison.Ordinal))
            .Select(t => t.Trim('"'))
            .Distinct()
            .ToArray();

        switches.Should().BeSubsetOf(AllowedSwitches);
    }

    [Fact]
    public void DefaultConfigurationEmitsAValidInvocation()
    {
        var args = InvokeBuild(new StrykerConfiguration
        {
            ProjectPath = "src/App/App.csproj",
            TestProjects = new List<string> { "tests/App.Tests/App.Tests.csproj" },
            ConfigFilePath = "stryker-config.json",
            WorkingDirectory = "/tmp/fixture"
        });

        foreach (var forbidden in ForbiddenSwatches())
        {
            args.Should().NotContain(forbidden);
        }
    }

    private static IEnumerable<string> ForbiddenSwatches() => ForbiddenSwitches;
}