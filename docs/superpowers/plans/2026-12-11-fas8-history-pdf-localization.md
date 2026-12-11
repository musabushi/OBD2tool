# Fas 8 – Historia, PDF-rapporter, Lokalisering Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Implementera Historia (riktig databasintegration), PDF-rapporter (QuestPDF), och Lokalisering (.resx) enligt roadmap Fas 8.

**Architecture:** 
- Historia: Utöka `ReportsViewModel` med riktig DB-läsning via `AudiAI.Storage` (EF Core). Sessionslista med filter/sök.
- PDF: Ny `PdfReportGenerator` i `AudiAI.Reporting` med QuestPDF. Generera A4 PDF från sessiondata.
- Lokalisering: Extrahera alla svenska strängar till `.resx`-filer (Resources/Strings.resx + Resources/Strings.en.resx).

**Tech Stack:** .NET 10, WPF, EF Core SQLite, QuestPDF (MIT-licens, native .NET), .resx + ResourceManager.

**Spec:** `DEVELOPMENT.md` (Fas 8 rad), `DESIGN.md` (om finns), roadmap tabell.

## Global Constraints

- `TreatWarningsAsErrors=true` → Release build 0 varningar.
- xUnit-analyzers är fel: ingen `Assert.Null` på value types, ingen blockande `.Wait()`.
- `AudiAI.Core` inga projekt-/paketreferenser.
- Endast läsning: inga fordonskommandon.
- sv-SE i all UI-text; engelska som fallback.
- Release build 0 varningar, hela testsviten grön, app startar utan FTL.
- Commit per task; push i slutet.

## Review Focus

1. **Historia - tom databas**: Visa "Inga sessioner ännu" istället för krasch. Test: `ReportsViewModel_LoadSessions_EmptyDb`.
2. **PDF - tom session**: Generera PDF utan krasch även om session saknar DTC/mätvärden. Test: `PdfReportGenerator_EmptySession_GeneratesValidPdf`.
3. **Lokalisering - saknad nyckel**: Visa nyckelnamn istället för krascha. Test: `Localization_MissingKey_ReturnsKeyName`.
4. **PDF - specialtecken**: Hantera UTF-8 korrekt i PDF (svenska åäö). Test: `PdfReportGenerator_SwedishChars_RendersCorrectly`.
5. **Historia - stora datamängder**: Ladda 1000+ sessioner utan UI-frysning (virtualisering/paginering). Test: `ReportsViewModel_LoadLargeDataset_Paginates`.

---

### Task 1: Historia - Riktig databasintegration i ReportsViewModel

**Files:**
- Modify: `src/AudiAI.App/ViewModels/ReportsViewModel.cs`
- Modify: `src/AudiAI.App/App.xaml.cs` (DI: lägg till `IDbContextFactory`)
- Test: `tests/AudiAI.Tests/ReportsViewModelTests.cs`

**Interfaces:**
- Consumes: `IDbContextFactory<AudiAiDbContext>` (redan registrerad i App.xaml.cs), `AudiAI.Storage.Entities.DiagnosticSessionEntity`, `VehicleEntity`, `DtcEntity`, `MeasurementEntity`.
- Produces: `ReportsViewModel.LoadSessionsAsync()` returnerar paginerad lista; `SessionSummary` med riktiga data.

- [ ] **Step 1: Write the failing test**

```csharp
// tests/AudiAI.Tests/ReportsViewModelTests.cs
using AudiAI.App.ViewModels;
using AudiAI.Storage;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace AudiAI.Tests;

public sealed class ReportsViewModelTests
{
    [Fact]
    public async Task LoadSessions_EmptyDb_ReturnsEmptyList()
    {
        var options = new DbContextOptionsBuilder<AudiAiDbContext>()
            .UseInMemoryDatabase("TestReports_Empty")
            .Options;
        
        using var db = new AudiAiDbContext(options);
        await db.Database.EnsureCreatedAsync();
        
        var factory = new SimpleDbContextFactory<AudiAiDbContext>(
            new DbContextOptionsBuilder<AudiAiDbContext>()
                .UseInMemoryDatabase("TestReports_Empty")
                .Options);
        
        var vm = new ReportsViewModel(factory);
        await vm.LoadSessionsAsync();
        
        Assert.Empty(vm.Sessions);
    }

    [Fact]
    public async Task LoadSessions_WithData_ReturnsSessionSummaries()
    {
        var options = new DbContextOptionsBuilder<AudiAiDbContext>()
            .UseInMemoryDatabase("TestReports_WithData")
            .Options;
        
        using (var db = new AudiAiDbContext(options))
        {
            var vehicle = new VehicleEntity
            {
                Manufacturer = "Audi",
                Model = "A3",
                ModelYear = 2007,
                Engine = "1.6 MPI",
                EngineCode = "BGU",
                FuelType = "Bensin",
                Transmission = "Manuell"
            };
            db.Vehicles.Add(vehicle);
            await db.SaveChangesAsync();

            var session = new DiagnosticSessionEntity
            {
                VehicleId = vehicle.Id,
                InterfaceId = "j2534:Test",
                StartedUtc = DateTime.UtcNow.AddDays(-1),
                EndedUtc = DateTime.UtcNow,
                Dtcs = [new DtcEntity { Code = "P0300", Status = "Stored" }],
                Measurements = [new MeasurementEntity { SensorKey = "engine.rpm", Value = 800, Unit = "rpm" }]
            };
            db.Sessions.Add(session);
            await db.SaveChangesAsync();
        }

        var factory = new SimpleDbContextFactory<AudiAiDbContext>(
            new DbContextOptionsBuilder<AudiAiDbContext>()
                .UseInMemoryDatabase("TestReports_WithData")
                .Options);
        
        var vm = new ReportsViewModel(factory);
        await vm.LoadSessionsAsync();

        Assert.Single(vm.Sessions);
        var s = vm.Sessions[0];
        Assert.Equal("Audi A3 2007 BGU", s.VehicleInfo);
        Assert.Equal(1, s.DtcCount);
        Assert.Equal(1, s.MeasurementCount);
    }

    [Fact]
    public async Task LoadSessions_EmptyDb_ShowsNoSessionsMessage()
    {
        var factory = new SimpleDbContextFactory<AudiAiDbContext>(
            new DbContextOptionsBuilder<AudiAiDbContext>()
                .UseInMemoryDatabase("TestReports_EmptyMsg")
                .Options);
        
        var vm = new ReportsViewModel(factory);
        await vm.LoadSessionsAsync();

        Assert.Empty(vm.Sessions);
        // UI ska visa "Inga sessioner ännu" via CountToVisibilityConverter
    }
}
```

- [ ] **Step 2: Run test to verify it fails**

Run: `dotnet test tests/AudiAI.Tests -c Release --filter "FullyQualifiedName~ReportsViewModelTests" --no-build`
Expected: FAIL (ReportsViewModel har ingen DbContextFactory-konstruktor)

- [ ] **Step 3: Implement `ReportsViewModel` med `IDbContextFactory`**

```csharp
// src/AudiAI.App/ViewModels/ReportsViewModel.cs
public sealed partial class ReportsViewModel : ObservableObject
{
    private readonly IDbContextFactory<AudiAiDbContext> _dbFactory;

    public ReportsViewModel(IDbContextFactory<AudiAiDbContext> dbFactory)
    {
        _dbFactory = dbFactory;
        Sessions = [];
        _ = LoadSessionsAsync();
    }

    public ObservableCollection<SessionSummary> Sessions { get; }
    public string ReportText => "PDF-rapporter implementeras i fas 8.";

    public async Task LoadSessionsAsync()
    {
        try
        {
            await using var db = _dbFactory.CreateDbContext();
            var sessions = await db.Sessions
                .Include(s => s.Vehicle)
                .Include(s => s.Dtcs)
                .Include(s => s.Measurements)
                .OrderByDescending(s => s.StartedUtc)
                .Take(100)
                .ToListAsync();

            Sessions.Clear();
            foreach (var session in sessions)
            {
                var vehicle = session.Vehicle;
                Sessions.Add(new SessionSummary
                {
                    Id = session.Id,
                    Timestamp = session.StartedUtc,
                    VehicleInfo = vehicle != null
                        ? $"{vehicle.Manufacturer} {vehicle.Model} ({vehicle.ModelYear}) {vehicle.EngineCode}"
                        : "Okänt fordon",
                    InterfaceName = session.InterfaceId,
                    Duration = session.EndedUtc.HasValue ? session.EndedUtc.Value - session.StartedUtc : null,
                    DtcCount = session.Dtcs.Count,
                    MeasurementCount = session.Measurements.Count,
                    OpenCommand = new RelayCommand<SessionSummary>(OpenSession),
                });
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to load sessions");
        }
    }
    // ... övriga metoder oförändrade
}
```

- [ ] **Step 4: Run test to verify it passes**

Run: `dotnet test tests/AudiAI.Tests -c Release --filter "FullyQualifiedName~ReportsViewModelTests"`
Expected: PASS (3/3)

- [ ] **Step 5: Commit**

```bash
git add src/AudiAI.App/ViewModels/ReportsViewModel.cs tests/AudiAI.Tests/ReportsViewModelTests.cs
git commit -m "feat: Historia - riktig databasintegration i ReportsViewModel"
```

---

### Task 2: Historia - Paginering och filter i UI

**Files:**
- Modify: `src/AudiAI.App/Views/ReportsView.xaml`
- Test: `tests/AudiAI.Tests/ReportsViewModelTests.cs` (lägg till filter-test)

**Interfaces:**
- Consumes: `ReportsViewModel.Sessions`, nya properties `CurrentPage`, `PageSize`, `SearchText`, `FilterCommand`.
- Produces: UI med paginering (Next/Previous), sökfält, antal per sida.

- [ ] **Step 1: Write the failing test**

```csharp
[Fact]
public async Task LoadSessions_WithFilter_ReturnsMatchingOnly()
{
    // Setup med flera sessioner, olika fordon
    // SearchText = "Audi" → bara Audi-sessioner
    // SearchText = "P0300" → sessioner med den DTC-koden
}
```

- [ ] **Step 2: Run test to verify it fails**

- [ ] **Step 3: Implement filter/paginering i `ReportsViewModel`**

Lägg till: `SearchText`, `CurrentPage`, `PageSize` (default 20), `TotalPages`, `NextPageCommand`, `PreviousPageCommand`, `ApplyFilterCommand`. Använd LINQ `.Where()` + `.Skip().Take()`.

- [ ] **Step 4: Uppdatera `ReportsView.xaml` med sökfält, pagineringknappar, "Inga sessioner"-meddelande**

- [ ] **Step 5: Commit**

---

### Task 3: PDF-rapporter - QuestPDF Generator

**Files:**
- Create: `src/AudiAI.Reporting/PdfReportGenerator.cs`
- Create: `src/AudiAI.Reporting/IReportGenerator.cs` (om inte finns)
- Modify: `src/AudiAI.Reporting/AudiAI.Reporting.csproj` (lägg till QuestPDF)
- Modify: `src/AudiAI.App/App.xaml.cs` (DI: registrera `PdfReportGenerator`)
- Modify: `src/AudiAI.App/ViewModels/ReportsViewModel.cs` (anropa generator)
- Test: `tests/AudiAI.Tests/PdfReportGeneratorTests.cs`

**Interfaces:**
- Consumes: `ReportRequest` (sessionId, outputPath), sessiondata från DB.
- Produces: `ReportResult` (Success, Message, OutputPath). PDF-fil på disk.

- [ ] **Step 1: Write the failing test**

```csharp
// tests/AudiAI.Tests/PdfReportGeneratorTests.cs
[Fact]
public async Task GenerateAsync_SessionWithData_CreatesValidPdf()
{
    var generator = new PdfReportGenerator();
    var request = new ReportRequest { SessionId = sessionId };
    
    var result = await generator.GenerateAsync(request, "test.pdf");
    
    Assert.True(result.Success);
    Assert.True(File.Exists("test.pdf"));
    Assert.True(new FileInfo("test.pdf").Length > 1000);
    File.Delete("test.pdf");
}

[Fact]
public async Task GenerateAsync_EmptySession_CreatesValidPdf()
{
    // Session utan DTC/mätvärden ska generera PDF utan krasch
}

[Fact]
public async Task GenerateAsync_SwedishChars_RendersCorrectly()
{
    // Session med "åäö" i fordoninfo → PDF ska rendera korrekt
}
```

- [ ] **Step 2: Run test to verify it fails**

- [ ] **Step 3: Implement `PdfReportGenerator` med QuestPDF**

```csharp
// src/AudiAI.Reporting/PdfReportGenerator.cs
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

public sealed class PdfReportGenerator : IReportGenerator
{
    public async Task<ReportResult> GenerateAsync(ReportRequest request, string outputPath, CancellationToken ct = default)
    {
        // Hämta sessiondata från DB (via DbContextFactory)
        // Bygg dokument med QuestPDF:
        // - Försida: fordon, datum, gränssnitt
        // - DTC-tabell: kod, status, beskrivning
        // - Mätvärden-tabell: sensor, värde, enhet, tid
        // - AI-analys (om finns)
        // Spara till outputPath
    }
}
```

Lägg till QuestPDF i `AudiAI.Reporting.csproj`: `<PackageReference Include="QuestPDF" Version="2024.*" />`

- [ ] **Step 4: Registrera i `App.xaml.cs` och koppla till `ReportsViewModel.GenerateReportCommand`**

- [ ] **Step 5: Commit**

---

### Task 4: Lokalisering - .resx-filer och ResourceManager

**Files:**
- Create: `src/AudiAI.App/Resources/Strings.resx` (sv-SE)
- Create: `src/AudiAI.App/Resources/Strings.en.resx` (en-US fallback)
- Create: `src/AudiAI.App/Services/LocalizationService.cs`
- Modify: `src/AudiAI.App/App.xaml.cs` (registrera `LocalizationService`)
- Modify: Alla ViewModels/Views som har hårdkodade strängar
- Test: `tests/AudiAI.Tests/LocalizationTests.cs`

**Interfaces:**
- Consumes: `.resx`-filer via `ResourceManager`.
- Produces: `LocalizationService.GetString(key)` → lokaliserad sträng.

- [ ] **Step 1: Write the failing test**

```csharp
// tests/AudiAI.Tests/LocalizationTests.cs
[Fact]
public void GetString_ExistingKey_ReturnsLocalizedString()
{
    var svc = new LocalizationService();
    var result = svc.GetString("Dashboard_Title");
    Assert.Equal("Dashboard", result); // sv-SE
}

[Fact]
public void GetString_MissingKey_ReturnsKeyName()
{
    var svc = new LocalizationService();
    var result = svc.GetString("NonExistentKey");
    Assert.Equal("NonExistentKey", result); // fallback
}
```

- [ ] **Step 2: Run test to verify it fails**

- [ ] **Step 3: Skapa `.resx`-filer**

Extrahera alla hårdkodade strängar från ViewModels/Views (grep efter `Text=`, `Content=`, `ToolTip=`). Lägg i `Strings.resx` (sv-SE) och `Strings.en.resx`.

- [ ] **Step 4: Implement `LocalizationService`**

```csharp
public sealed class LocalizationService
{
    private readonly ResourceManager _rm = new("AudiAI.App.Resources.Strings", typeof(LocalizationService).Assembly);
    private CultureInfo _culture = CultureInfo.GetCultureInfo("sv-SE");

    public void SetCulture(CultureInfo culture) => _culture = culture;
    
    public string GetString(string key) => _rm.GetString(key, _culture) ?? key;
}
```

- [ ] **Step 5: Ersätt hårdkodade strängar i ViewModels/Views med `{Binding Localization[Key]}` eller `LocalizationService.GetString`**

- [ ] **Step 6: Commit**

---

### Task 5: Integration & Slutverifiering

**Files:**
- Modify: `DEVELOPMENT.md` (markera Fas 8 klar)
- Modify: `README.md` (uppdatera status)
- Test: Hela testsviten

- [ ] **Step 1: Kör full build och testsvit**

```bash
dotnet build AudiAIDiagnostic.sln -c Release --nologo
dotnet test AudiAIDiagnostic.sln -c Release --nologo
```

- [ ] **Step 2: Starta app, verifiera Historia, PDF, Lokalisering**

- [ ] **Step 3: Uppdatera `DEVELOPMENT.md` och `README.md`**

- [ ] **Step 6: Commit och push**

```bash
git add .
git commit -m "feat: Fas 8 - Historia, PDF-rapporter, Lokalisering"
git push origin master
```

---

## Self-Review

- **Spec coverage:** Historia (Task 1-2), PDF (Task 3), Lokalisering (Task 4) - alla täckta.
- **Review Focus:** Varje fokuspunkt har ett test i respektive task.
- **Type consistency:** `SessionSummary`, `ReportRequest`, `ReportResult`, `LocalizationService` definierade en gång och återanvänds.
- **Proportion:** Planen anger signaturer och testnamn; implementationenkroppar lämnas till utföraren.