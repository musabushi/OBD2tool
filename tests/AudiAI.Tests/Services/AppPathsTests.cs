using AudiAI.App.Services;
using Xunit;

namespace AudiAI.Tests.Services;

public sealed class AppPathsTests : IDisposable
{
    private readonly string _directory = Path.Combine(
        Path.GetTempPath(), "audiai-vcds-" + Guid.NewGuid().ToString("N"));

    public AppPathsTests() => Directory.CreateDirectory(_directory);

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Fact]
    public void ResolveVcdsLabelsDirectory_UsesDefaultWhenSettingIsNull()
    {
        var resolved = AppPaths.ResolveVcdsLabelsDirectory(new AppSettings());

        Assert.Equal(AppPaths.DefaultVcdsLabelsDirectory, resolved);
    }

    [Fact]
    public void ResolveVcdsLabelsDirectory_UsesExistingConfiguredDirectory()
    {
        var settings = new AppSettings { VcdsLabelsPath = _directory };

        Assert.Equal(_directory, AppPaths.ResolveVcdsLabelsDirectory(settings));
    }

    [Fact]
    public void ResolveVcdsLabelsDirectory_FallsBackWhenConfiguredDirectoryIsMissing()
    {
        var settings = new AppSettings { VcdsLabelsPath = Path.Combine(_directory, "finns-inte") };

        Assert.Equal(AppPaths.DefaultVcdsLabelsDirectory, AppPaths.ResolveVcdsLabelsDirectory(settings));
    }
}
