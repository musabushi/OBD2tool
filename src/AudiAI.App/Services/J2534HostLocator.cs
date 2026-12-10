using System.IO;

namespace AudiAI.App.Services;

/// <summary>
/// Finds the published 32-bit J2534 host executable. The host is a separate
/// self-contained x86 publish (see README), so it is not part of the WPF build output;
/// look next to the app first, then walk up towards the repository root where
/// <c>artifacts\j2534host</c> lives during development.
/// </summary>
public static class J2534HostLocator
{
    public const string HostFileName = "AudiAI.J2534Host.exe";

    public static string Resolve(
        string? startDirectory = null,
        string? configuredPath = null,
        string? installedHostPath = null)
    {
        var start = string.IsNullOrWhiteSpace(startDirectory)
            ? AppContext.BaseDirectory
            : startDirectory;

        if (!string.IsNullOrWhiteSpace(configuredPath))
        {
            var configuredFullPath = Path.GetFullPath(configuredPath);
            if (File.Exists(configuredFullPath))
            {
                return configuredFullPath;
            }
        }

        var installed = installedHostPath ?? Path.Combine(AppPaths.J2534HostDirectory, HostFileName);

        foreach (var candidate in EnumerateCandidates(start, installed))
        {
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        // Nothing found: return the conventional location so the caller reports an honest,
        // specific error instead of guessing a working path.
        return Path.Combine(start, "artifacts", "j2534host", HostFileName);
    }

    private static IEnumerable<string> EnumerateCandidates(string startDirectory, string installedHostPath)
    {
        // Deployment location written by the host publish step. It survives a clean or a
        // rebuild of the repository, so it is preferred over the in-repository artifacts.
        yield return installedHostPath;

        var directory = new DirectoryInfo(startDirectory);
        while (directory is not null)
        {
            yield return Path.Combine(directory.FullName, "artifacts", "j2534host", HostFileName);
            directory = directory.Parent;
        }
    }

    private static IEnumerable<string> EnumerateCandidates(string startDirectory)
    {
        // Deployment location written by the host publish step. It survives a clean or a
        // rebuild of the repository, so it is preferred over the in-repository artifacts.
        yield return Path.Combine(AppPaths.J2534HostDirectory, HostFileName);

        var directory = new DirectoryInfo(startDirectory);
        while (directory is not null)
        {
            yield return Path.Combine(directory.FullName, "artifacts", "j2534host", HostFileName);
            directory = directory.Parent;
        }
    }
}
