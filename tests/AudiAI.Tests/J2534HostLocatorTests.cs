using AudiAI.App.Services;
using Xunit;

namespace AudiAI.Tests;

public sealed class J2534HostLocatorTests
{
    [Fact]
    public void Resolve_FindsHostInRepositoryArtifactsFromNestedBuildOutput()
    {
        var root = CreateTempRoot();
        try
        {
            var exe = Path.Combine(root, "artifacts", "j2534host", J2534HostLocator.HostFileName);
            Directory.CreateDirectory(Path.GetDirectoryName(exe)!);
            File.WriteAllText(exe, "stub");

            var start = Path.Combine(root, "src", "AudiAI.App", "bin", "Release", "net10.0-windows");
            Directory.CreateDirectory(start);

            Assert.Equal(exe, J2534HostLocator.Resolve(start));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Resolve_PrefersExistingConfiguredPath()
    {
        var root = CreateTempRoot();
        try
        {
            var configured = Path.Combine(root, "custom", J2534HostLocator.HostFileName);
            Directory.CreateDirectory(Path.GetDirectoryName(configured)!);
            File.WriteAllText(configured, "stub");

            var start = Path.Combine(root, "src", "AudiAI.App");
            Directory.CreateDirectory(start);

            Assert.Equal(configured, J2534HostLocator.Resolve(start, configured));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Resolve_FallsBackToConventionalPathWhenHostIsMissing()
    {
        var root = CreateTempRoot();
        try
        {
            var start = Path.Combine(root, "src", "AudiAI.App");
            Directory.CreateDirectory(start);

            var expected = Path.Combine(start, "artifacts", "j2534host", J2534HostLocator.HostFileName);

            Assert.Equal(expected, J2534HostLocator.Resolve(start));
            Assert.False(File.Exists(expected));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static string CreateTempRoot()
    {
        var root = Path.Combine(Path.GetTempPath(), "audiai-locator-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        return root;
    }
}
