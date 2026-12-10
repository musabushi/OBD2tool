# VAG-katalog och D-PDU-probe — implementationsplan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Visa VCDS-mätblock i appen (artikelnummer och chassibläddring) och verifiera att VW:s D-PDU API svarar — utan biltrafik.

**Architecture:** Läsaren i `AudiAI.Vehicle` får en sökmetod som följer omdirigeringar över hela katalogen. En ny WPF-sida (`VagCatalogViewModel` + `VagCatalogView`) visar resultatet och rör aldrig en session. Ett fristående konsolprogram i `tools/` P/Invokar `PDUAPI_VW.dll` med ISO 22900-2-signaturer och validerar strukturer innan pekare läses.

**Tech Stack:** .NET 10, WPF, CommunityToolkit.Mvvm, xUnit, `System.Runtime.InteropServices` (endast i probe-projektet).

**Spec:** `docs/superpowers/specs/2026-12-09-vag-catalog-and-dpdu-probe-design.md`

## Global Constraints

- Skrivskyddat: ingen kodning, adaptation, aktivering, säkerhetsåtkomst eller ECU-programmering.
- Inga påhittade värden eller anslutningar;ingen hårdvarutrafik från appen eller från nya sidan.
- `AudiAI.Core` har inga projekt-/paketreferenser; inget bibliotek refererar WPF/applagret.
- `TreatWarningsAsErrors=true` (root `Directory.Build.props`); bygget ska ge 0 varningar.
- Svenska UI-strängar. En diagnostiksession i taget; J2534 och VAS blandas aldrig.
- Inga ändringar i VCDS, ODIS, drivrutiner, Windows-inställningar eller VAS-firmware.
- Inget Ross-Tech-innehåll kopieras in i repot; `.lbl` läses på plats.
- Alla tester ska kunna köras utan VCDS-installation, DLL eller hårdvara.

## Review Focus

- Artikelnummer med mellanslag/gemener/indexbokstav (t.ex. `8p0 907 279 c`) måste hitta rätt fil — testas i Task 1.
- Saknad eller felkonfigurerad VCDS-katalog måste ge tydligt besked och en användbar sida — testas i Task 3.
- En vald omdirigeringsfil får aldrig visa en tom "mätblock"-panel som ser ut som data — testas i Task 4.
- Omdirigering mot krypterad `.clb` måste markeras, inte krascha — testas i Task 4 (och befintligt bibliotekstest).
- Probe utan DLL/fel arkitektur eller med okända argument måste ge exit-kod och besked, aldrig anropa anslutningsfunktioner — testas i Task 6 och verifieras manuellt i Task 7.

---

## Filkarta

**Skapas**

- `src/AudiAI.App/ViewModels/VagCatalogViewModel.cs` — sidans tillstånd, sökning, bläddring
- `src/AudiAI.App/Views/VagCatalogView.xaml` + `.xaml.cs` — vyn
- `tests/AudiAI.Tests/Vag/VagCatalogViewModelTests.cs`
- `tests/AudiAI.Tests/Services/AppPathsTests.cs`
- `tools/AudiAI.VwDpduProbe/AudiAI.VwDpduProbe.csproj`
- `tools/AudiAI.VwDpduProbe/ProbeOptions.cs`
- `tools/AudiAI.VwDpduProbe/PduNative.cs`
- `tools/AudiAI.VwDpduProbe/Program.cs`
- `tests/AudiAI.Tests/VwDpduProbe/ProbeOptionsTests.cs`

**Ändras**

- `src/AudiAI.Vehicle/Vag/VagLabelLibrary.cs` — `ResolveByPartNumber`
- `src/AudiAI.App/Services/AppPaths.cs` — `VcdsLabelsPath` + upplösning
- `src/AudiAI.App/ViewModels/SettingsViewModel.cs` + `Views/SettingsView.xaml` — visa sökväg
- `src/AudiAI.App/Resources/Theme.Dark.xaml` — TextBox/ListBox-stilar
- `src/AudiAI.App/App.xaml` + `App.xaml.cs` — DataTemplate och DI
- `src/AudiAI.App/ViewModels/MainViewModel.cs` — nionde sidan
- `tests/AudiAI.Tests/Vag/VagLabelLibraryTests.cs` — nya tester
- `tests/AudiAI.Tests/ViewModelTests.cs` — 9 sidor
- `tests/AudiAI.Tests/AudiAI.Tests.csproj` — referens till probe-projektet
- `AudiAIDiagnostic.sln` — probe-projektet
- `README.md` — status

---

### Task 1: `ResolveByPartNumber` i VCDS-biblioteket

**Files:**
- Modify: `src/AudiAI.Vehicle/Vag/VagLabelLibrary.cs`
- Test: `tests/AudiAI.Tests/Vag/VagLabelLibraryTests.cs`

**Interfaces:**
- Consumes: `FindByPartNumber(string, string?)`, `Resolve(VagLabelFile, string, string?)`, `ResolveByChassis(string, string, string?)`, `LabelFiles`, `Load(VagLabelSummary)`
- Produces: `VagLabelFile? ResolveByPartNumber(string? partNumber, string? engineCode = null, string? chassisHint = null)`

- [ ] **Step 1: Skriv de fyra testerna**

Lägg till i `VagLabelLibraryTests` (samma hjälpmetoder `WriteLabel`/`_directory` som finns):

```csharp
[Fact]
public void ResolveByPartNumber_FindsRedirectWithoutChassisHint()
{
    WriteLabel("8P-09", """
        REDIRECT,8P0-907-279-23-B.LBL,8P0-907-279
        REDIRECT,8P0-907-279-23-H.LBL,8P0-907-279-C
        """);
    WriteLabel("8P0-907-279-23-B", "001,0,Basis\n001,1,Spänning,(G1),Range: 0...15 V");
    WriteLabel("8P0-907-279-23-H", "001,0,Highend\n001,1,Spänning,(G1),Range: 0...15 V");
    var library = new VagLabelLibrary(_directory);

    var resolved = library.ResolveByPartNumber("8p0 907 279 c");

    Assert.NotNull(resolved);
    Assert.Equal("8P0-907-279-23-H", resolved!.Id);
}

[Fact]
public void ResolveByPartNumber_PrefersExactIndexAcrossFiles()
{
    WriteLabel("8P-09", "REDIRECT,8P0-907-279-23-B.LBL,8P0-907-279");
    WriteLabel("8P-10", "REDIRECT,8P0-907-279-23-H.LBL,8P0-907-279-C");
    WriteLabel("8P0-907-279-23-B", "001,0,Basis\n001,1,Spänning,(G1),Range: 0...15 V");
    WriteLabel("8P0-907-279-23-H", "001,0,Highend\n001,1,Spänning,(G1),Range: 0...15 V");
    var library = new VagLabelLibrary(_directory);

    var resolved = library.ResolveByPartNumber("8P0 907 279 C");

    Assert.NotNull(resolved);
    Assert.Equal("8P0-907-279-23-H", resolved!.Id);
}

[Fact]
public void ResolveByPartNumber_MatchesDirectFileWithEngineCode()
{
    WriteLabel("06A-906-033-BGU", "001,0,General\n001,1,Engine Speed,(G28),Range: 0...6500 RPM");
    var library = new VagLabelLibrary(_directory);

    var resolved = library.ResolveByPartNumber("06A 906 033", "bgu");

    Assert.NotNull(resolved);
    Assert.Equal("06A-906-033-BGU", resolved!.Id);
}

[Fact]
public void ResolveByPartNumber_ReturnsNullWhenNothingMatches()
{
    WriteLabel("8P-09", "REDIRECT,8P0-907-279-23-B.LBL,8P0-907-279");
    var library = new VagLabelLibrary(_directory);

    Assert.Null(library.ResolveByPartNumber("XYZ 000 000"));
    Assert.Null(library.ResolveByPartNumber(""));
}
```

- [ ] **Step 2: Kör testerna och se dem faila**

Run: `dotnet test tests/AudiAI.Tests/AudiAI.Tests.csproj -c Release --filter "FullyQualifiedName~ResolveByPartNumber"`
Expected: build error `CS1061` (metoden finns inte).

- [ ] **Step 3: Implementera metoden**

I `VagLabelLibrary`, efter `ResolveByChassis`:

```csharp
public VagLabelFile? ResolveByPartNumber(string? partNumber, string? engineCode = null, string? chassisHint = null)
{
    if (string.IsNullOrWhiteSpace(partNumber) && string.IsNullOrWhiteSpace(engineCode))
    {
        return null;
    }

    // 1. Direkt filnamn (exakt id, motorkod eller artikelprefix).
    var direct = FindByPartNumber(partNumber ?? string.Empty, engineCode);
    if (direct is not null)
    {
        var resolvedDirect = Resolve(Load(direct), partNumber ?? string.Empty, engineCode);
        if (resolvedDirect is not null)
        {
            return resolvedDirect;
        }
    }

    // 2. Chassit som snabbväg, om användaren angett ett.
    if (!string.IsNullOrWhiteSpace(chassisHint))
    {
        var byChassis = ResolveByChassis(chassisHint, partNumber ?? string.Empty, engineCode);
        if (byChassis is not null)
        {
            return byChassis;
        }
    }

    // 3. Genomsök alla filers omdirigeringar. Högsta matchstyrka vinner;
    //    lika starka träffar avgörs av fil-id för ett stabilt resultat.
    VagLabelFile? best = null;
    var bestStrength = 0;
    foreach (var summary in _byId.Values.OrderBy(source => source.Id, StringComparer.OrdinalIgnoreCase))
    {
        var file = Load(ToSummary(summary));
        if (!file.IsRedirectOnly)
        {
            continue;
        }

        var strength = 0;
        foreach (var redirect in file.Redirects)
        {
            if (!redirect.TargetIsReadable)
            {
                continue;
            }

            strength = Math.Max(strength, redirect.MatchStrength(partNumber, engineCode));
        }

        if (strength > bestStrength)
        {
            bestStrength = strength;
            best = file;
            if (strength >= 2)
            {
                break;
            }
        }
    }

    return best is null ? null : Resolve(best, partNumber ?? string.Empty, engineCode);
}
```

- [ ] **Step 4: Kör testerna igen**

Run: `dotnet test tests/AudiAI.Tests/AudiAI.Tests.csproj -c Release --filter "FullyQualifiedName~Vag"`
Expected: alla gröna (28 tester).

- [ ] **Step 5: Commit**

```bash
git add src/AudiAI.Vehicle/Vag/VagLabelLibrary.cs tests/AudiAI.Tests/Vag/VagLabelLibraryTests.cs
git commit -m "feat: slå upp VCDS-mätblock via artikelnummer över hela katalogen"
```

---

### Task 2: Sökväg till VCDS i inställningarna

**Files:**
- Modify: `src/AudiAI.App/Services/AppPaths.cs`
- Modify: `src/AudiAI.App/ViewModels/SettingsViewModel.cs`
- Modify: `src/AudiAI.App/Views/SettingsView.xaml`
- Test: `tests/AudiAI.Tests/Services/AppPathsTests.cs`

**Interfaces:**
- Produces: `AppSettings.VcdsLabelsPath` (`string?`), `AppPaths.DefaultVcdsLabelsDirectory` (`const string`), `AppPaths.ResolveVcdsLabelsDirectory(AppSettings) -> string`, `SettingsViewModel.VcdsLabelsPath` (`string`)

- [ ] **Step 1: Skriv testerna**

```csharp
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
```

- [ ] **Step 2: Kör och se fail**

Run: `dotnet test tests/AudiAI.Tests/AudiAI.Tests.csproj -c Release --filter "FullyQualifiedName~AppPathsTests"`
Expected: `CS0117` (`VcdsLabelsPath`/`DefaultVcdsLabelsDirectory` saknas).

- [ ] **Step 3: Implementera**

I `AppPaths`:

```csharp
public const string DefaultVcdsLabelsDirectory = @"C:\Ross-Tech\VCDS\Labels";

public static string ResolveVcdsLabelsDirectory(AppSettings settings)
{
    ArgumentNullException.ThrowIfNull(settings);
    return !string.IsNullOrWhiteSpace(settings.VcdsLabelsPath)
        && Directory.Exists(settings.VcdsLabelsPath)
            ? settings.VcdsLabelsPath
            : DefaultVcdsLabelsDirectory;
}
```

I `AppSettings`:

```csharp
/// <summary>Override för VCDS label-katalog. Null = auto-upptäckt standardväg.</summary>
public string? VcdsLabelsPath { get; set; }
```

I `SettingsViewModel`:

```csharp
public string VcdsLabelsPath => AppPaths.ResolveVcdsLabelsDirectory(_settings.Current);
```

I `SettingsView.xaml`, lägg en rad i befintlig informationslista (samma mönster som `DatabasePath`-raden):

```xml
<TextBlock Text="VCDS LABEL-FILER" Style="{StaticResource CardTitle}" FontSize="10" Margin="0,12,0,0" />
<TextBlock Text="{Binding VcdsLabelsPath}" Foreground="{StaticResource TextSecondaryBrush}" TextWrapping="Wrap" />
```

- [ ] **Step 4: Kör testerna**

Run: `dotnet test tests/AudiAI.Tests/AudiAI.Tests.csproj -c Release --filter "FullyQualifiedName~AppPathsTests"`
Expected: 3 passed.

- [ ] **Step 5: Commit**

```bash
git add src/AudiAI.App/Services/AppPaths.cs src/AudiAI.App/ViewModels/SettingsViewModel.cs src/AudiAI.App/Views/SettingsView.xaml tests/AudiAI.Tests/Services/AppPathsTests.cs
git commit -m "feat: konfigurerbar sokvag till VCDS label-filer"
```

---

### Task 3: `VagCatalogViewModel` — artikelnummersökning

**Files:**
- Create: `src/AudiAI.App/ViewModels/VagCatalogViewModel.cs`
- Test: `tests/AudiAI.Tests/Vag/VagCatalogViewModelTests.cs`

**Interfaces:**
- Consumes: `VagLabelLibrary.ResolveByPartNumber(string?, string?, string?)`, `VagLabelLibrary.IsAvailable`, `.Count`, `.Directory`
- Produces:
  - `VagCatalogViewModel(VehicleProfile profile, VagLabelLibrary library)`
  - `IsAvailable: bool`, `LibraryStatus: string`, `PartNumber: string`, `EngineCode: string`, `Chassis: string`, `StatusText: string`
  - `Groups: ObservableCollection<VagMeasuringBlockGroup>`, `Redirects: ObservableCollection<VagLabelRedirect>`, `HasGroups: bool`, `HasRedirects: bool`
  - `SearchByPartNumberCommand`
  - `static string DeriveChassis(string? model)`

- [ ] **Step 1: Skriv testerna**

```csharp
using System.Text;
using AudiAI.App.ViewModels;
using AudiAI.Core.Models;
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
```

- [ ] **Step 2: Kör och se fail**

Run: `dotnet test tests/AudiAI.Tests/AudiAI.Tests.csproj -c Release --filter "FullyQualifiedName~VagCatalogViewModelTests"`
Expected: `CS0246` (`VagCatalogViewModel` finns inte).

- [ ] **Step 3: Implementera view model**

Skapa `VagCatalogViewModel` som `public sealed partial class ... : ObservableObject` med:

- fält `_library`
- `IsAvailable => _library.IsAvailable`
- `LibraryStatus`: om `!IsAvailable` → `$"VCDS label-filer hittades inte: {_library.Directory}"`; annars `$"{_library.Count} label-filer · {CountEncryptedClb()} krypterade .clb visas inte"`. `CountEncryptedClb()` räknar `*.clb` i `_library.Directory`, fångar `IOException`/`UnauthorizedAccessException` och returnerar 0.
- `[ObservableProperty]` för `partNumber`, `engineCode`, `chassis`, `statusText`, `selectedLabel`
- `Chassis` initieras till `DeriveChassis(profile.Model)`
- `Groups`, `Redirects` som `ObservableCollection<>`
- `HasGroups`, `HasRedirects` som `[ObservableProperty]`
- `DeriveChassis`: `Regex.Match(model ?? "", @"\b[0-9][A-Z]\b")`; returnera matchvärdet eller `string.Empty`
- `[RelayCommand] SearchByPartNumber()` enligt flödet i spec §4.2:
  - tomt nummer → `ClearResults(); StatusText = "Ange ett artikelnummer först."`
  - `ResolveByPartNumber(PartNumber, EngineCode, Chassis)` → null: `ClearResults(); StatusText = $"Ingen label-fil matchar \"{PartNumber}\"."`
  - annars `ShowFile(file)`
- `ShowFile(VagLabelFile file)`: töm båda listorna, fyll `Groups`/`Redirects`, sätt `HasGroups`/`HasRedirects`, status:
  - grupper: `$"{file.Id} · {Groups.Count} grupper"`
  - bara omdirigering: `$"{file.Id} är en omdirigering ({Redirects.Count} mål). Ange artikelnummer och välj Lös upp."`
- `ClearResults()`: töm listor, `HasGroups = HasRedirects = false`

`VagLabelEntry` (samma fil):

```csharp
public sealed record VagLabelEntry
{
    public required VagLabelFile File { get; init; }
    public string Id => File.Id;
    public string DisplayName => File.IsRedirectOnly
        ? $"{File.Id} · omdirigering ({File.Redirects.Count})"
        : $"{File.Id} · {File.Groups.Count} grupper";
}
```

- [ ] **Step 4: Kör testerna**

Run: `dotnet test tests/AudiAI.Tests/AudiAI.Tests.csproj -c Release --filter "FullyQualifiedName~VagCatalogViewModelTests"`
Expected: 5 passed.

- [ ] **Step 5: Commit**

```bash
git add src/AudiAI.App/ViewModels/VagCatalogViewModel.cs tests/AudiAI.Tests/Vag/VagCatalogViewModelTests.cs
git commit -m "feat: sok VCDS-matblock pa artikelnummer i view model"
```

---

### Task 4: Chassibläddring, val och upplösning

**Files:**
- Modify: `src/AudiAI.App/ViewModels/VagCatalogViewModel.cs`
- Test: `tests/AudiAI.Tests/Vag/VagCatalogViewModelTests.cs`

**Interfaces:**
- Produces: `LabelFiles: ObservableCollection<VagLabelEntry>`, `SelectedLabel: VagLabelEntry?`, `BrowseChassisCommand`, `ResolveSelectedCommand`

- [ ] **Step 1: Skriv testerna**

```csharp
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

    vm.SelectedLabel = vm.LabelFiles.Single();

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
    vm.SelectedLabel = vm.LabelFiles.Single();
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
    vm.SelectedLabel = vm.LabelFiles.Single();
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
```

- [ ] **Step 2: Kör och se fail**

Run: `dotnet test tests/AudiAI.Tests/AudiAI.Tests.csproj -c Release --filter "FullyQualifiedName~VagCatalogViewModelTests"`
Expected: `CS1061` för `LabelFiles`/`BrowseChassisCommand`.

- [ ] **Step 3: Implementera**

Lägg till:

```csharp
public ObservableCollection<VagLabelEntry> LabelFiles { get; } = [];

[RelayCommand]
public void BrowseChassis()
{
    LabelFiles.Clear();
    SelectedLabel = null;
    ClearResults();

    foreach (var summary in _library.FindByChassis(Chassis))
    {
        LabelFiles.Add(new VagLabelEntry { File = _library.Load(summary) });
    }

    StatusText = LabelFiles.Count == 0
        ? $"Inga label-filer för chassi \"{Chassis}\"."
        : $"{LabelFiles.Count} filer för chassi {Chassis}.";
}

partial void OnSelectedLabelChanged(VagLabelEntry? value)
{
    if (value is not null)
    {
        ShowFile(value.File);
    }
}

[RelayCommand]
public void ResolveSelected()
{
    if (SelectedLabel is null)
    {
        StatusText = "Välj en label-fil först.";
        return;
    }

    var resolved = _library.Resolve(SelectedLabel.File, PartNumber, EngineCode);
    if (resolved is null)
    {
        ClearResults();
        StatusText = "Kunde inte lösa upp omdirigeringen med angivet artikelnummer.";
        return;
    }

    ShowFile(resolved);
}
```

- [ ] **Step 4: Kör alla VAG-tester**

Run: `dotnet test tests/AudiAI.Tests/AudiAI.Tests.csproj -c Release --filter "FullyQualifiedName~Vag"`
Expected: alla gröna.

- [ ] **Step 5: Commit**

```bash
git add src/AudiAI.App/ViewModels/VagCatalogViewModel.cs tests/AudiAI.Tests/Vag/VagCatalogViewModelTests.cs
git commit -m "feat: bladdra VCDS-label-filer per chassi och los upp omdirigeringar"
```

---

### Task 5: Vyn, DI och navigation

**Files:**
- Create: `src/AudiAI.App/Views/VagCatalogView.xaml`, `src/AudiAI.App/Views/VagCatalogView.xaml.cs`
- Modify: `src/AudiAI.App/Resources/Theme.Dark.xaml`, `src/AudiAI.App/App.xaml`, `src/AudiAI.App/App.xaml.cs`, `src/AudiAI.App/ViewModels/MainViewModel.cs`
- Test: `tests/AudiAI.Tests/ViewModelTests.cs`

**Interfaces:**
- Consumes: `VagCatalogViewModel` (Task 3/4), `AppPaths.ResolveVcdsLabelsDirectory` (Task 2)
- Produces: `NavigationEntry("vag", "VAG-katalog", "▦", vag)`; DI-singleton `VagLabelLibrary` och `VagCatalogViewModel`

- [ ] **Step 1: Uppdatera sidtestet**

I `ViewModelTests`, ändra antalet sidor 8 → 9 och lägg:

```csharp
Assert.Contains(vm.Pages, page => page.Key == "vag");
```

- [ ] **Step 2: Kör och se fail**

Run: `dotnet test tests/AudiAI.Tests/AudiAI.Tests.csproj -c Release --filter "FullyQualifiedName~ViewModelTests"`
Expected: FAIL (8 sidor, ingen `vag`).

- [ ] **Step 3: Lägg temastilar för TextBox och ListBox**

I `Theme.Dark.xaml`, efter `Button`-stilen:

```xml
<Style TargetType="TextBox">
    <Setter Property="Background" Value="{StaticResource SurfaceAltBrush}" />
    <Setter Property="Foreground" Value="{StaticResource TextPrimaryBrush}" />
    <Setter Property="BorderBrush" Value="{StaticResource BorderBrush}" />
    <Setter Property="BorderThickness" Value="1" />
    <Setter Property="Padding" Value="8,6" />
    <Setter Property="CaretBrush" Value="{StaticResource TextPrimaryBrush}" />
</Style>

<Style TargetType="ListBox">
    <Setter Property="Background" Value="Transparent" />
    <Setter Property="BorderThickness" Value="0" />
    <Setter Property="Foreground" Value="{StaticResource TextPrimaryBrush}" />
    <Setter Property="ScrollViewer.HorizontalScrollBarVisibility" Value="Disabled" />
</Style>
```

- [ ] **Step 4: Skapa vyn**

`VagCatalogView.xaml`: `UserControl` med `Grid` (rader `Auto`, `Auto`, `*`):

- Rad 0: `Border` `CardBorder` med rubrik `VAG-KATALOG`, `{Binding LibraryStatus}` och `{Binding StatusText}` (`Caption`, `TextWrapping="Wrap"`).
- Rad 1: `Border` `CardBorder` med två rader inmatning:
  - `TextBox Text="{Binding PartNumber, UpdateSourceTrigger=PropertyChanged}" Width="220"`, `TextBox Text="{Binding EngineCode, ...}" Width="100"`, `Button Content="Sök" Command="{Binding SearchByPartNumberCommand}"`
  - `TextBox Text="{Binding Chassis, ...}" Width="100"`, `Button Content="Bläddra" Command="{Binding BrowseChassisCommand}"`
  - etiketter i `Caption`-stil
- Rad 2: `Grid` två kolumner (`260`, `*`):
  - vänster: `ListBox ItemsSource="{Binding LabelFiles}" SelectedItem="{Binding SelectedLabel}"` med `DisplayMemberPath="DisplayName"`, rubrik "CHASSI-FILER"
  - höger: `ScrollViewer`; överst en `StackPanel` med `Visibility="{Binding HasRedirects, Converter={StaticResource BoolToVisibility}}"` som listar `Redirects` (mål-id, artikelnummer, "krypterad" när `TargetIsReadable` är false); under en `ItemsControl ItemsSource="{Binding Groups}"` med `DataTemplate`: gruppens `DisplayName` i `SectionHeading`-stil och fältrader `{Binding DisplayName}` + `{Binding RangeText}` i `Caption`.
  - knappen "Lös upp med artikelnummer" (`ResolveSelectedCommand`) i redirect-panelen.

Lägg i `Theme.Dark.xaml`:

```xml
<BooleanToVisibilityConverter x:Key="BoolToVisibility" />
```

Code-behind: `public partial class VagCatalogView : UserControl { public VagCatalogView() => InitializeComponent(); }`

- [ ] **Step 5: Koppla DataTemplate och DI**

`App.xaml`, efter OBD-II-mallen:

```xml
<DataTemplate DataType="{x:Type vm:VagCatalogViewModel}">
    <views:VagCatalogView />
</DataTemplate>
```

`App.xaml.cs`, före `VagCatalogViewModel`-registreringen:

```csharp
services.AddSingleton(sp => new VagLabelLibrary(
    AppPaths.ResolveVcdsLabelsDirectory(sp.GetRequiredService<AppSettingsService>().Current)));
services.AddSingleton<VagCatalogViewModel>();
```

`MainViewModel`: lägg `VagCatalogViewModel vag` som sista konstruktorparameter, fält och sida:

```csharp
new NavigationEntry("vag", "VAG-katalog", "▦", vag)
```

- [ ] **Step 6: Bygg och kör testerna**

Run: `dotnet build AudiAIDiagnostic.sln -c Release --nologo`
Expected: 0 varningar, 0 fel.

Run: `dotnet test tests/AudiAI.Tests/AudiAI.Tests.csproj -c Release --filter "FullyQualifiedName~ViewModelTests"`
Expected: PASS.

- [ ] **Step 7: Starta appen och verifiera**

```powershell
Get-Process -Name "AudiAI.App" -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Process dotnet -ArgumentList "run --project src/AudiAI.App -c Release --no-build"
Start-Sleep -Seconds 10
Get-Content "$env:LOCALAPPDATA\AudiAIDiagnostic\logs\audi-ai-$(Get-Date -Format yyyyMMdd).log" -Tail 5
```

Expected: processen svarar och loggen visar "Databas klar" utan fel. Sidan "VAG-katalog" finns i menyn och visar `1 189 label-filer · 1 818 krypterade .clb visas inte` på denna maskin.

- [ ] **Step 8: Commit**

```bash
git add src/AudiAI.App/Views/VagCatalogView.xaml src/AudiAI.App/Views/VagCatalogView.xaml.cs src/AudiAI.App/Resources/Theme.Dark.xaml src/AudiAI.App/App.xaml src/AudiAI.App/App.xaml.cs src/AudiAI.App/ViewModels/MainViewModel.cs tests/AudiAI.Tests/ViewModelTests.cs
git commit -m "feat: VAG-katalog som sida i appen"
```

---

### Task 6: Probe-projekt och argumenttolkning

**Files:**
- Create: `tools/AudiAI.VwDpduProbe/AudiAI.VwDpduProbe.csproj`, `tools/AudiAI.VwDpduProbe/ProbeOptions.cs`, `tools/AudiAI.VwDpduProbe/Program.cs`
- Modify: `AudiAIDiagnostic.sln`, `tests/AudiAI.Tests/AudiAI.Tests.csproj`
- Test: `tests/AudiAI.Tests/VwDpduProbe/ProbeOptionsTests.cs`

**Interfaces:**
- Produces:
  - `ProbeOptions { string DllPath; bool IncludeModules; bool ShowHelp; }`
  - `ProbeOptions.TryParse(string[] args, out ProbeOptions options, out string? error)` (`bool`)
  - `ProbeOptions.DefaultDllPath` (`const string`)

- [ ] **Step 1: Skriv testerna**

```csharp
using AudiAI.VwDpduProbe;
using Xunit;

namespace AudiAI.Tests.VwDpduProbe;

public sealed class ProbeOptionsTests
{
    [Fact]
    public void TryParse_NoArguments_UsesDefaults()
    {
        Assert.True(ProbeOptions.TryParse([], out var options, out var error));
        Assert.Null(error);
        Assert.Equal(ProbeOptions.DefaultDllPath, options.DllPath);
        Assert.False(options.IncludeModules);
    }

    [Fact]
    public void TryParse_ModulesFlag_IsRead()
    {
        Assert.True(ProbeOptions.TryParse(["--modules"], out var options, out _));
        Assert.True(options.IncludeModules);
    }

    [Fact]
    public void TryParse_DllArgument_OverridesPath()
    {
        Assert.True(ProbeOptions.TryParse(["--dll", @"C:\test\PDUAPI.dll"], out var options, out _));
        Assert.Equal(@"C:\test\PDUAPI.dll", options.DllPath);
    }

    [Fact]
    public void TryParse_HelpFlag_IsRead()
    {
        Assert.True(ProbeOptions.TryParse(["--help"], out var options, out _));
        Assert.True(options.ShowHelp);
    }

    [Theory]
    [InlineData("--unknown")]
    [InlineData("--dll")]
    public void TryParse_InvalidArguments_ReportAnError(string argument)
    {
        Assert.False(ProbeOptions.TryParse([argument], out _, out var error));
        Assert.False(string.IsNullOrWhiteSpace(error));
    }
}
```

- [ ] **Step 2: Skapa projektet och se testet faila**

```bash
dotnet new console -o tools/AudiAI.VwDpduProbe --force
dotnet sln AudiAIDiagnostic.sln add tools/AudiAI.VwDpduProbe/AudiAI.VwDpduProbe.csproj --solution-folder tools
dotnet add tests/AudiAI.Tests/AudiAI.Tests.csproj reference tools/AudiAI.VwDpduProbe/AudiAI.VwDpduProbe.csproj
```

Sätt i `AudiAI.VwDpduProbe.csproj` (behåll root-`Directory.Build.props`):

```xml
<PropertyGroup>
  <OutputType>Exe</OutputType>
  <TargetFramework>net10.0</TargetFramework>
  <RootNamespace>AudiAI.VwDpduProbe</RootNamespace>
  <AssemblyName>AudiAI.VwDpduProbe</AssemblyName>
</PropertyGroup>
```

Run: `dotnet test tests/AudiAI.Tests/AudiAI.Tests.csproj -c Release --filter "FullyQualifiedName~ProbeOptionsTests"`
Expected: `CS0246` (`ProbeOptions`).

- [ ] **Step 3: Implementera `ProbeOptions`**

```csharp
namespace AudiAI.VwDpduProbe;

public sealed record ProbeOptions
{
    public const string DefaultDllPath = @"C:\Program Files\VW_PDUAPI_OS\PDUAPI_VW.dll";

    public required string DllPath { get; init; }
    public bool IncludeModules { get; init; }
    public bool ShowHelp { get; init; }

    public static bool TryParse(string[] args, out ProbeOptions options, out string? error)
    {
        var dllPath = DefaultDllPath;
        var includeModules = false;
        var showHelp = false;

        for (var index = 0; index < args.Length; index++)
        {
            switch (args[index])
            {
                case "--modules":
                    includeModules = true;
                    break;
                case "--help" or "-h":
                    showHelp = true;
                    break;
                case "--dll":
                    if (index + 1 >= args.Length || string.IsNullOrWhiteSpace(args[index + 1]))
                    {
                        options = default!;
                        error = "--dll kräver en sökväg.";
                        return false;
                    }

                    dllPath = args[++index];
                    break;
                default:
                    options = default!;
                    error = $"Okänt argument: {args[index]}";
                    return false;
            }
        }

        options = new ProbeOptions
        {
            DllPath = dllPath,
            IncludeModules = includeModules,
            ShowHelp = showHelp
        };
        error = null;
        return true;
    }
}
```

- [ ] **Step 4: Minimal `Program.cs`**

```csharp
using AudiAI.VwDpduProbe;

if (!ProbeOptions.TryParse(args, out var options, out var error))
{
    Console.Error.WriteLine(error);
    Console.Error.WriteLine("Användning: AudiAI.VwDpduProbe [--modules] [--dll <sökväg>] [--help]");
    return 1;
}

if (options.ShowHelp)
{
    Console.WriteLine("AudiAI.VwDpduProbe — läs-only D-PDU-probe");
    Console.WriteLine("  (inget)      PDUConstruct/PDUDestruct");
    Console.WriteLine("  --modules    lista moduler via PDUGetModuleIds");
    Console.WriteLine("  --dll <path> annan PDUAPI-dll");
    return 0;
}

Console.WriteLine($"DLL: {options.DllPath}");
return 0;
```

- [ ] **Step 5: Kör testerna**

Run: `dotnet test tests/AudiAI.Tests/AudiAI.Tests.csproj -c Release --filter "FullyQualifiedName~ProbeOptionsTests"`
Expected: 7 passed (5 metoder, varav en theory med 2 fall).

- [ ] **Step 6: Commit**

```bash
git add tools/AudiAI.VwDpduProbe AudiAIDiagnostic.sln tests/AudiAI.Tests/AudiAI.Tests.csproj tests/AudiAI.Tests/VwDpduProbe/ProbeOptionsTests.cs
git commit -m "feat: probe-projekt for VW D-PDU API med argumenttolkning"
```

---

### Task 7: Probe fas 1 och `--modules`

**Files:**
- Create: `tools/AudiAI.VwDpduProbe/PduNative.cs`
- Modify: `tools/AudiAI.VwDpduProbe/Program.cs`

**Interfaces:**
- Produces:
  - `PduNative.Load(string dllPath) -> PduApi?` (`PduApi` håller delegates + `IDisposable`)
  - `PduApi.Construct(out IntPtr handle) -> uint`, `PduApi.Destruct(IntPtr handle) -> uint`, `PduApi.GetModuleIds(IntPtr handle, out IntPtr item) -> uint`, `PduApi.DestroyItem(IntPtr item) -> uint`
  - `PduNative.ModuleItemType = 0x1600`, `PduNative.MaxModuleEntries = 64`

- [ ] **Step 1: Skapa `PduNative.cs`**

Structar (x64, naturlig packning):

```csharp
[StructLayout(LayoutKind.Sequential)]
public struct PduModuleItem
{
    public uint ItemType;
    public uint NumEntries;
    public IntPtr ModuleData;
}

[StructLayout(LayoutKind.Sequential)]
public struct PduModuleData
{
    public uint ModuleTypeId;
    public uint HMod;
    public IntPtr VendorModuleName;
    public IntPtr VendorAdditionalInfo;
    public uint ModuleStatus;
}
```

Delegates:

```csharp
[UnmanagedFunctionPointer(CallingConvention.Winapi)]
private delegate uint ConstructDelegate(IntPtr optionStr, out IntPtr apiTag);

[UnmanagedFunctionPointer(CallingConvention.Winapi)]
private delegate uint DestructDelegate(IntPtr apiTag);

[UnmanagedFunctionPointer(CallingConvention.Winapi)]
private delegate uint GetModuleIdsDelegate(IntPtr apiTag, out IntPtr moduleItem);

[UnmanagedFunctionPointer(CallingConvention.Winapi)]
private delegate uint DestroyItemDelegate(IntPtr item);
```

`PduApi.Load`: `NativeLibrary.Load(path)` → `GetExport` för `PDUConstruct`, `PDUDestruct`, `PDUGetModuleIds`, `PDUDestroyItem`; `Marshal.GetDelegateForFunctionPointer<T>`. Om någon export saknas: returnera null med orsak via `out string? error`.

`Construct`: `Marshal.StringToHGlobalAnsi(string.Empty)` i `try/finally` med `Marshal.FreeHGlobal`.

- [ ] **Step 2: Bygg probe-programmet och verifiera fas 1 manuellt**

Run: `dotnet run --project tools/AudiAI.VwDpduProbe -c Release --`
Expected: `PDUConstruct: 0x00000000 (OK)` och `PDUDestruct: 0x00000000 (OK)` — eller en annan statuskod som skrivs ut utan krasch. Spara den faktiska utdatan; inget antagande förs in i koden.

Om DLL saknas: `Exit 4` med texten `DLL hittades inte: <sökväg>`.

- [ ] **Step 3: Implementera `--modules`**

Efter lyckad construct:

1. `GetModuleIds` → status. Om status != 0: skriv ut och avsluta `2`.
2. Läs `PduModuleItem` via `Marshal.PtrToStructure<PduModuleItem>(item)`.
3. Om `ItemType != 0x1600` eller `NumEntries > 64`: skriv
   `Strukturkontroll misslyckades (ItemType=0x…, NumEntries=…). Ingen pekare lästes.` och avsluta `3`.
4. Loopa `NumEntries`: läs `PduModuleData` på `ModuleData + i * Marshal.SizeOf<PduModuleData>()`; skriv modultyp, hMod, namn (`PtrToStringAnsi` om pekaren inte är noll), status i hex.
5. `DestroyItem(item)` i `finally`, därefter `Destruct`.

Skriv alltid sist:

```text
Ingen anslutning till bil har gjorts. Inga ComLogicalLinks skapades.
```

- [ ] **Step 4: Kör `--modules` manuellt**

Run: `dotnet run --project tools/AudiAI.VwDpduProbe -c Release -- --modules`
Expected: antingen en modullista eller en tydlig statuskod/strukturvarning — aldrig en krasch och aldrig något `PDUModuleConnect`-anrop. Notera faktisk utdata i commit-sammanfattningen.

- [ ] **Step 5: Bygg hela lösningen**

Run: `dotnet build AudiAIDiagnostic.sln -c Release --nologo`
Expected: 0 varningar, 0 fel.

- [ ] **Step 6: Commit**

```bash
git add tools/AudiAI.VwDpduProbe/PduNative.cs tools/AudiAI.VwDpduProbe/Program.cs
git commit -m "feat: las-only D-PDU-probe med strukturvalidering"
```

---

### Task 8: Dokumentation och slutverifiering

**Files:**
- Modify: `README.md`
- Modify: `docs/VCDS-LABEL-DATA.md`
- Modify: `docs/PDUAPI-VW-D-PDU.md`

**Interfaces:**
- Consumes: allt ovan.

- [ ] **Step 1: Uppdatera `docs/VCDS-LABEL-DATA.md`**

Lägg en kort sektion "I appen": sidan `VAG-katalog`, artikelnummer + chassibläddring, att `.clb` inte listas och att sökvägen kan överstyras med `VcdsLabelsPath`.

- [ ] **Step 2: Uppdatera `docs/PDUAPI-VW-D-PDU.md`**

Lägg under "Nästa verifieringssteg" en rad om att `tools/AudiAI.VwDpduProbe` nu finns, vad fas 1/`--modules` gör, och den faktiska utdatan från Task 7 (ordagrant, ingen tolkning).

- [ ] **Step 3: Uppdatera `README.md`**

Lägg `VAG-katalog` i funktionstabellen och `AudiAI.VwDpduProbe` under verktyg. Uppdatera antalet tester till det faktiska antalet.

- [ ] **Step 4: Kör allt**

```bash
dotnet build AudiAIDiagnostic.sln -c Release --nologo
dotnet test AudiAIDiagnostic.sln -c Release --nologo --no-build
```

Expected: 0 varningar, 0 fel; alla tester gröna (129 befintliga + nya).

- [ ] **Step 5: Starta appen en sista gång**

Samma kommando som Task 5 steg 7; verifiera loggen och att sidan visar rätt antal.

- [ ] **Step 6: Commit**

```bash
git add README.md docs/VCDS-LABEL-DATA.md docs/PDUAPI-VW-D-PDU.md
git commit -m "docs: VAG-katalog i appen och D-PDU-probe"
```
