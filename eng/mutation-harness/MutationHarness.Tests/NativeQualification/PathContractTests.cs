using FluentAssertions;
using MutationHarness.NativeQualification;
using Xunit;

namespace MutationHarness.Tests.NativeQualification;

/// <summary>
/// Portable path contract regression evidence (Phase B).
///
/// The predecessor implementation passed project and test-project values to
/// the native engine with POSIX forward-slash separators. That form works on
/// Windows and aborts on Linux with
/// "System.FormatException: Commandline could not be parsed", so the harness
/// produced Windows-only native qualification. These tests pin the contract
/// that fixes it.
/// </summary>
public sealed class PathContractTests
{
    [Fact]
    public void ToNativeSeparators_ConvertsPosixSlashesToNativeSeparator()
    {
        var input = "src/NativeQual/NativeQual.csproj";
        var expected = Path.Combine("src", "NativeQual", "NativeQual.csproj");

        PathContract.ToNativeSeparators(input).Should().Be(expected);
    }

    [Fact]
    public void ToNativeSeparators_IsIdempotent()
    {
        var once = PathContract.ToNativeSeparators("src/App/App.csproj");
        PathContract.ToNativeSeparators(once).Should().Be(once);
    }

    [Fact]
    public void ToNativeSeparators_EmptyThrows()
    {
        var act = () => PathContract.ToNativeSeparators("");
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void ResolveProjectPath_ExistingFile_ReturnsAbsoluteNativePath()
    {
        var repoRoot = new DirectoryInfo(AppContext.BaseDirectory);
        while (repoRoot is not null &&
               !File.Exists(Path.Combine(repoRoot.FullName, "MutationHarness.Tests", "MutationHarness.Tests.csproj")))
        {
            repoRoot = repoRoot.Parent;
        }

        repoRoot.Should().NotBeNull("repository root must be discoverable");

        var resolved = PathContract.ResolveProjectPath(
            repoRoot!.FullName,
            Path.Combine("MutationHarness.Tests", "MutationHarness.Tests.csproj"));

        resolved.Should().NotBeNullOrEmpty();
        Path.IsPathRooted(resolved).Should().BeTrue("engine requires an absolute target");
        resolved.Should().Be(PathContract.ToNativeSeparators(resolved));
        File.Exists(resolved).Should().BeTrue();
    }

    [Fact]
    public void ResolveProjectPath_MissingFile_FailsClosed()
    {
        var act = () => PathContract.ResolveProjectPath(
            Directory.GetCurrentDirectory(), "does/not/exist.csproj");

        act.Should().Throw<FileNotFoundException>(
            "a missing engine target must fail closed, never silently run against nothing");
    }

    [Fact]
    public void ResolveDirectory_ExistingDirectory_ReturnsAbsoluteNativePath()
    {
        var resolved = PathContract.ResolveDirectory(Directory.GetCurrentDirectory(), ".");

        resolved.Should().NotBeNullOrEmpty();
        Path.IsPathRooted(resolved).Should().BeTrue();
    }

    [Fact]
    public void ResolveDirectory_MissingDirectory_FailsClosed()
    {
        var act = () => PathContract.ResolveDirectory(
            Directory.GetCurrentDirectory(), "no/such/directory");

        act.Should().Throw<DirectoryNotFoundException>();
    }

    [Fact]
    public void ResolveProjectPath_AcceptsPathsWithSpaces()
    {
        var tmp = Path.Combine(Path.GetTempPath(), "path contract spaces");
        Directory.CreateDirectory(tmp);
        try
        {
            var proj = Path.Combine(tmp, "My App.csproj");
            File.WriteAllText(proj, "<Project />");

            var resolved = PathContract.ResolveProjectPath(Path.GetTempPath(), "path contract spaces/My App.csproj");
            resolved.Should().Be(proj);
        }
        finally
        {
            Directory.Delete(tmp, true);
        }
    }

    [Fact]
    public void ResolveProjectPath_AcceptsRootedPaths()
    {
        var tmp = Path.Combine(Path.GetTempPath(), "path contract rooted");
        Directory.CreateDirectory(tmp);
        try
        {
            var proj = Path.Combine(tmp, "Rooted.csproj");
            File.WriteAllText(proj, "<Project />");

            var resolved = PathContract.ResolveProjectPath("/should/be/ignored", proj);
            resolved.Should().Be(proj);
        }
        finally
        {
            Directory.Delete(tmp, true);
        }
    }

    [Fact]
    public void IsGlobPattern_IdentifiesGlobs()
    {
        PathContract.IsGlobPattern("src/**/*.ts").Should().BeTrue();
        PathContract.IsGlobPattern("src/App/App.csproj").Should().BeFalse();
    }

    [Fact]
    public void NativeSeparator_MatchesPlatform()
    {
        PathContract.NativeSeparator.Should().Be(Path.DirectorySeparatorChar);
    }
}