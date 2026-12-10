# Förbättra VAG-katalogen — implementationsplan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Lägg till sparade favorit-artikelnummer och export av mätblock på VAG-katalog-sidan, så användaren kan snabbt nå sina ECU:er och spara mätblockdefinitioner lokalt.

**Architecture:** `VagCatalogViewModel` får en lista med favoriter (sparade i `settings.json` via `AppSettingsService`) och en export-kommando som skriver mätblock till en textfil i `%LOCALAPPDATA%\AudiAIDiagnostic\exports\`.

**Tech Stack:** .NET 10, WPF, CommunityToolkit.Mvvm, `System.Text.Json`, `System.IO`.

**Spec:** Inget separat designdokument; beslut fattas i planen.

## Global Constraints

- Skrivskyddat: ingen hårdvarukontakt, ingen session.
- Inga påhittade värden.
- `TreatWarningsAsErrors=true`; 0 varningar.
- Svenska UI-strängar.
- Alla tester utan bil, VCDS eller DLL.

## Review Focus

- Exportfil får inte skriva över befintlig fil utan användarens vetskap (eller så används tidsstämpel i filnamnet).
- Favorit-artikelnummer som inte finns i katalogen ska ge tydligt felmeddelande, inte krasch.
- Export av en omdirigeringsfil utan mål ska inte skapa tom export.

## Filkarta

**Skapas**
- `src/AudiAI.App/Services/VagCatalogExportService.cs` — export av mätblock till fil
- `tests/AudiAI.Tests/Services/VagCatalogExportServiceTests.cs`

**Ändras**
- `src/AudiAI.App/Services/AppSettings.cs` — `VagCatalogFavorites` (lista artikelnummer)
- `src/AudiAI.App/ViewModels/VagCatalogViewModel.cs` — favoritlista, export-kommando
- `src/AudiAI.App/Views/VagCatalogView.xaml` — favorit-lista, export-knapp
- `tests/AudiAI.Tests/Vag/VagCatalogViewModelTests.cs` — nya tester för favoriter/export

---

### Task 1: Favorit-artikelnummer i inställningarna

**Files:**
- Modify: `src/AudiAI.App/Services/AppSettings.cs`
- Test: `tests/AudiAI.Tests/Services/AppSettingsFavoritesTests.cs` (kan läggas i befintlig AppPathsTests eller ny fil)

**Interfaces:**
- Consumes: `AppSettingsService.Current`
- Produces: `AppSettings.VagCatalogFavorites` (`List<string>`)

- [ ] **Step 1: Skriv test**

```csharp
[Fact]
public void VagCatalogFavorites_DefaultsToEmptyList()
{
    var settings = new AppSettings();
    Assert.NotNull(settings.VagCatalogFavorites);
    Assert.Empty(settings.VagCatalogFavorites);
}
```

- [ ] **Step 2: Kör testet och se det faila** — `CS0117` (property finns inte).

- [ ] **Step 3: Implementera**

```csharp
public List<string> VagCatalogFavorites { get; set; } = new();
```

- [ ] **Step 4: Kör testet** — ska passa.

- [ ] **Step 5: Commit**

```bash
git add src/AudiAI.App/Services/AppSettings.cs tests/AudiAI.Tests/Services/AppSettingsFavoritesTests.cs
git commit -m "feat: VagCatalogFavorites i AppSettings"
```

---

### Task 2: Favoritlista i VAG-katalogens view model

**Files:**
- Modify: `src/AudiAI.App/ViewModels/VagCatalogViewModel.cs`
- Test: `tests/AudiAI.Tests/Vag/VagCatalogViewModelTests.cs` (lägg till nya tester)

**Interfaces:**
- Consumes: `AppSettingsService`, `VagLabelLibrary.ResolveByPartNumber`
- Produces: `Favorites: ObservableCollection<string>`, `AddToFavoritesCommand`, `RemoveFromFavoritesCommand`, `LoadFavoriteCommand`

- [ ] **Step 1: Skriv tester**

```csharp
[Fact]
public void AddToFavorites_StoresPartNumber()
{
    var vm = CreateViewModel();
    vm.PartNumber = "8P0 907 279 C";
    vm.AddToFavoritesCommand.Execute(null);
    Assert.Contains("8P0 907 279 C", vm.Favorites);
}

[Fact]
public void LoadFavorite_ResolvesAndShowsGroups()
{
    // skriv label, lägg till favorit, klicka LoadFavorite, verifiera grupper
}
```

- [ ] **Step 2: Kör testen och se dem faila**

- [ ] **Step 3: Implementera**

Lägg till `Favorites`, `AddToFavoritesCommand`, `RemoveFromFavoritesCommand`, `LoadFavoriteCommand` i `VagCatalogViewModel`. Favoriter sparas/laddas via `AppSettingsService`.

- [ ] **Step 4: Kör testen** — ska passa.

- [ ] **Step 5: Commit**

```bash
git add src/AudiAI.App/ViewModels/VagCatalogViewModel.cs tests/AudiAI.Tests/Vag/VagCatalogViewModelTests.cs
git commit -m "feat: favorit-artikelnummer i VAG-katalogen"
```

---

### Task 3: Export av mätblock

**Files:**
- Create: `src/AudiAI.App/Services/VagCatalogExportService.cs`
- Test: `tests/AudiAI.Tests/Services/VagCatalogExportServiceTests.cs`
- Modify: `src/AudiAI.App/ViewModels/VagCatalogViewModel.cs` (export-kommando)
- Modify: `src/AudiAI.App/Views/VagCatalogView.xaml` (export-knapp)

**Interfaces:**
- Consumes: `VagLabelFile`, `VagMeasuringBlockGroup`
- Produces: `Export(VagLabelFile file, string targetPath) -> string` (sökväg till exportfil)

- [ ] **Step 1: Skriv test för exporttjänsten**

```csharp
[Fact]
public void Export_WritesGroupsAndFieldsToFile()
{
    var service = new VagCatalogExportService();
    var file = new VagLabelFile { Id = "TEST", Groups = [ ... ] };
    var path = service.Export(file, tmpPath);
    Assert.True(File.Exists(path));
    var content = File.ReadAllText(path);
    Assert.Contains("TEST", content);
}
```

- [ ] **Step 2: Kör testet och se det faila** — `CS0246` (klass finns inte).

- [ ] **Step 3: Implementera `VagCatalogExportService`**

Skriver gruppnummer, gruppnamn, fält 1–4 med titel, komponent och område till en textfil med tidsstämpel i filnamnet.

- [ ] **Step 4: Lägg till export-kommando i view model och knapp i vyn**

- [ ] **Step 5: Kör alla tester** — ska passa.

- [ ] **Step 6: Commit**

```bash
git add src/AudiAI.App/Services/VagCatalogExportService.cs tests/AudiAI.Tests/Services/VagCatalogExportServiceTests.cs src/AudiAI.App/ViewModels/VagCatalogViewModel.cs src/AudiAI.App/Views/VagCatalogView.xaml
git commit -m "feat: exportera VCDS-mätblock från VAG-katalogen"
```

---

### Task 4: Full build och test

- [ ] **Step 1: Bygg**

Run: `dotnet build AudiAIDiagnostic.sln -c Release --nologo`
Expected: 0 varningar, 0 fel.

- [ ] **Step 2: Testa**

Run: `dotnet test AudiAIDiagnostic.sln -c Release --nologo --no-build`
Expected: alla gröna.

- [ ] **Step 3: Commit**

```bash
git commit -m "test: alla tester gröna efter VAG-katalogförbättringar"
```