using System.Text;
using AudiAI.App.Services;
using AudiAI.App.ViewModels;
using AudiAI.Vehicle;
using AudiAI.Vehicle.Vag;
using Xunit;

namespace AudiAI.Tests.Vag;

public sealed class VagCatalogViewModelTests : IDisposable
{
    private readonly string _directory = Path.Combine(
        Path.GetTempPath(), "audiai-vagcat-" + Guid.NewGuid().ToString("N"));

    public VagCatalogViewModelTests() => Directory.CreateDirectory(_directory);

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    private void WriteLabel(string id, string content) =>
        File.WriteAllText(Path.Combine(_directory, id + ".lbl"), content, Encoding.Latin1);

    private VagCatalogViewModel CreateViewModel() =>
        new(
            VehicleProfileRegistry.CreateDefault(),
            new VagLabelLibrary(_directory),
            new AppSettingsService(),
            new VagCatalogExportService());

    [Fact]
    public void Search_ResolvesPartNumberThroughRedirects()
    {
        WriteLabel("8P-09", "REDIRECT,8P0-907-279-23-H.LBL,8P0-907-279-C");
        WriteLabel("8P0-907-279-23-H", "001,0,Parkering\n001,1,Vänster fram");
        var vm = CreateViewModel();
        vm.PartNumber = "8P0 907 279 C";

        vm.SearchByPartNumberCommand.Execute(null);

        Assert.True(vm.HasGroups);
        Assert.False(vm.HasRedirects);
        Assert.Single(vm.Groups);
        Assert.Equal("001 – Parkering", vm.Groups[0].DisplayName);
        Assert.Contains("8P0-907-279-23-H", vm.StatusText, StringComparison.Ordinal);
    }

    [Fact]
    public void Search_ShowsGroupsForDirectFile()
    {
        WriteLabel("06A-906-033-BGU", "001,0,General\n001,1,Engine Speed,(G28),Range: 0...6500 RPM");
        var vm = CreateViewModel();
        vm.PartNumber = "06A 906 033";
        vm.EngineCode = "BGU";

        vm.SearchByPartNumberCommand.Execute(null);

        Assert.True(vm.HasGroups);
        Assert.Single(vm.Groups);
    }

    [Fact]
    public void Search_UnknownPartNumber_ReportsNoMatch()
    {
        WriteLabel("8P-09", "REDIRECT,8P0-907-279-23-B.LBL,8P0-907-279");
        var vm = CreateViewModel();
        vm.PartNumber = "XYZ 000 000";

        vm.SearchByPartNumberCommand.Execute(null);

        Assert.False(vm.HasGroups);
        Assert.Empty(vm.Groups);
        Assert.Contains("Ingen label-fil matchar", vm.StatusText, StringComparison.Ordinal);
    }

    [Fact]
    public void Search_EmptyPartNumber_AsksForNumber()
    {
        var vm = CreateViewModel();
        vm.PartNumber = "   ";

        vm.SearchByPartNumberCommand.Execute(null);

        Assert.Contains("Ange ett artikelnummer", vm.StatusText, StringComparison.Ordinal);
        Assert.Empty(vm.Groups);
    }

    [Fact]
    public void UnavailableLibrary_ReportsThePathAndCountsEncryptedFiles()
    {
        var missing = new VagCatalogViewModel(
            VehicleProfileRegistry.CreateDefault(),
            new VagLabelLibrary(Path.Combine(_directory, "finns-inte")),
            new AppSettingsService(),
            new VagCatalogExportService());

        Assert.False(missing.IsAvailable);
        Assert.Contains("hittades inte", missing.LibraryStatus, StringComparison.Ordinal);

        WriteLabel("8P-09", "001,0,General");
        File.WriteAllBytes(Path.Combine(_directory, "8P-01.clb"), [0x00, 0x2E]);
        var available = CreateViewModel();

        Assert.True(available.IsAvailable);
        Assert.Contains("1 krypterade .clb", available.LibraryStatus, StringComparison.Ordinal);
    }

    [Fact]
    public void Browse_ListsChassisFilesWithDisplayNames()
    {
        WriteLabel("8P-09", "REDIRECT,8P0-907-279-23-H.LBL,8P0-907-279-C");
        WriteLabel("8P-10", "001,0,Ljus\n001,1,Spänning");
        var vm = CreateViewModel();
        vm.Chassis = "8P";

        vm.BrowseChassisCommand.Execute(null);

        Assert.Equal(2, vm.LabelFiles.Count);
        Assert.Contains(vm.LabelFiles, entry => entry.DisplayName == "8P-09 · omdirigering (1)");
        Assert.Contains(vm.LabelFiles, entry => entry.DisplayName == "8P-10 · 1 grupper");
        Assert.Contains("2 filer", vm.StatusText, StringComparison.Ordinal);
    }

    [Fact]
    public void Browse_SelectingRedirectFile_ShowsRedirectsAndNoGroups()
    {
        WriteLabel("8P-09", "REDIRECT,8P0-907-279-23-H.LBL,8P0-907-279-C");
        WriteLabel("8P0-907-279-23-H", "001,0,Parkering\n001,1,Vänster fram");
        var vm = CreateViewModel();
        vm.Chassis = "8P";
        vm.BrowseChassisCommand.Execute(null);

        vm.SelectedLabel = vm.LabelFiles.First(entry => entry.Id == "8P-09");

        Assert.False(vm.HasGroups);
        Assert.True(vm.HasRedirects);
        Assert.Single(vm.Redirects);
        Assert.Equal("8P0-907-279-C", vm.Redirects[0].PartNumber);
    }

    [Fact]
    public void ResolveSelected_LoadsTargetGroups()
    {
        WriteLabel("8P-09", "REDIRECT,8P0-907-279-23-H.LBL,8P0-907-279-C");
        WriteLabel("8P0-907-279-23-H", "001,0,Parkering\n001,1,Vänster fram");
        var vm = CreateViewModel();
        vm.Chassis = "8P";
        vm.BrowseChassisCommand.Execute(null);
        vm.SelectedLabel = vm.LabelFiles.Single(entry => entry.Id == "8P-09");
        vm.PartNumber = "8P0 907 279 C";

        vm.ResolveSelectedCommand.Execute(null);

        Assert.True(vm.HasGroups);
        Assert.Single(vm.Groups);
        Assert.Equal("Vänster fram", vm.Groups[0].Fields[0].Title);
        Assert.Contains("8P0-907-279-23-H", vm.StatusText, StringComparison.Ordinal);
    }

    [Fact]
    public void ResolveSelected_WithoutMatch_ReportsFailure()
    {
        WriteLabel("8P-09", "REDIRECT,8P0-907-279-23-H.LBL,8P0-907-279-C");
        WriteLabel("8P0-907-279-23-H", "001,0,Parkering");
        var vm = CreateViewModel();
        vm.Chassis = "8P";
        vm.BrowseChassisCommand.Execute(null);
        vm.SelectedLabel = vm.LabelFiles.Single(entry => entry.Id == "8P-09");
        vm.PartNumber = "XYZ 000 000";

        vm.ResolveSelectedCommand.Execute(null);

        Assert.Contains("Kunde inte lösa upp", vm.StatusText, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("A3 8P", "8P")]
    [InlineData("Golf V (1K)", "1K")]
    [InlineData("Okänd", "")]
    [InlineData(null, "")]
    public void DeriveChassis_ExtractsPlatform(string? model, string expected)
    {
        Assert.Equal(expected, VagCatalogViewModel.DeriveChassis(model));
    }
}
