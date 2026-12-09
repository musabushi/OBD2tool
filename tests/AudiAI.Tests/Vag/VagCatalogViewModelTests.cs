using System.Text;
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
        new(AudiA3_8P_Bgu.Create(), new VagLabelLibrary(_directory));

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
            AudiA3_8P_Bgu.Create(),
            new VagLabelLibrary(Path.Combine(_directory, "finns-inte")));

        Assert.False(missing.IsAvailable);
        Assert.Contains("hittades inte", missing.LibraryStatus, StringComparison.Ordinal);

        WriteLabel("8P-09", "001,0,General");
        File.WriteAllBytes(Path.Combine(_directory, "8P-01.clb"), [0x00, 0x2E]);
        var available = CreateViewModel();

        Assert.True(available.IsAvailable);
        Assert.Contains("1 krypterade .clb", available.LibraryStatus, StringComparison.Ordinal);
    }
}
