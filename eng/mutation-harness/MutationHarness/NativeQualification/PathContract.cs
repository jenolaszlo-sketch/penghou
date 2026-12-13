using System.Runtime.InteropServices;

namespace MutationHarness.NativeQualification;

/// <summary>
/// Portable path contract for native engine invocation.
///
/// Phase B root cause: the hosted Linux Stryker.NET campaign aborted with
/// "System.FormatException: Commandline could not be parsed" from
/// Stryker.Core.Initialisation.InputFileResolver. The project and test-project
/// values reached the engine with POSIX forward-slash separators while the
/// engine's internal command-line resolution expected the platform-native
/// separator. Windows therefore succeeded and Linux failed on identical
/// inputs — a harness portability defect, not an upstream limitation.
///
/// The contract here converts every engine-facing path to the native
/// separator via System.IO.Path so the platform facilities do the work, and
/// fails closed on paths that cannot be made absolute or do not exist.
/// </summary>
public static class PathContract
{
    /// <summary>
    /// Normalizes an engine-facing project/test-project path to the
    /// platform-native separator form.
    /// </summary>
    public static string ToNativeSeparators(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new ArgumentException("path must not be empty", nameof(path));

        // Path.AltDirectorySeparatorChar is '/' on Windows and Path.DirectorySeparatorChar
        // is '\' there; on Unix both are '/'. Converting explicitly through
        // AltDirectorySeparatorChar handles Windows-authored POSIX paths on Windows,
        // and is a no-op on Unix.
        var normalized = path.Replace('/', Path.DirectorySeparatorChar)
                             .Replace('\\', Path.DirectorySeparatorChar);

        return normalized;
    }

    /// <summary>
    /// Resolves a repository-relative project path to an absolute native-separator
    /// path, failing closed when the file does not exist.
    /// </summary>
    public static string ResolveProjectPath(string repositoryRoot, string projectPath)
    {
        if (string.IsNullOrWhiteSpace(repositoryRoot))
            throw new ArgumentException("repositoryRoot must not be empty", nameof(repositoryRoot));
        if (string.IsNullOrWhiteSpace(projectPath))
            throw new ArgumentException("projectPath must not be empty", nameof(projectPath));

        var native = ToNativeSeparators(projectPath);
        var combined = Path.IsPathRooted(native)
            ? native
            : Path.Combine(repositoryRoot, native);

        var full = Path.GetFullPath(combined);

        if (!File.Exists(full))
            throw new FileNotFoundException(
                $"engine target does not exist: {full}", full);

        return full;
    }

    /// <summary>
    /// Resolves a directory (workspace/crate root) to an absolute native-separator
    /// path, failing closed when the directory does not exist.
    /// </summary>
    public static string ResolveDirectory(string repositoryRoot, string directory)
    {
        if (string.IsNullOrWhiteSpace(repositoryRoot))
            throw new ArgumentException("repositoryRoot must not be empty", nameof(repositoryRoot));
        if (string.IsNullOrWhiteSpace(directory))
            throw new ArgumentException("directory must not be empty", nameof(directory));

        var native = ToNativeSeparators(directory);
        var combined = Path.IsPathRooted(native)
            ? native
            : Path.Combine(repositoryRoot, native);

        var full = Path.GetFullPath(combined);

        if (!Directory.Exists(full))
            throw new DirectoryNotFoundException(
                $"engine workspace does not exist: {full}");

        return full;
    }

    /// <summary>
    /// Normalizes a glob pattern for engines that accept POSIX-style globs
    /// (StrykerJS mutate patterns). Globs are intentionally NOT converted to
    /// native separators; this documents that distinction.
    /// </summary>
    public static bool IsGlobPattern(string value) =>
        value.Contains('*') || value.Contains('?') || value.Contains('[');

    /// <summary>
    /// True when the process is running on Linux or macOS.
    /// </summary>
    public static bool IsUnixLike =>
        RuntimeInformation.IsOSPlatform(OSPlatform.Linux) ||
        RuntimeInformation.IsOSPlatform(OSPlatform.OSX);

    /// <summary>
    /// Platform-native separator character for diagnostics.
    /// </summary>
    public static char NativeSeparator => Path.DirectorySeparatorChar;
}