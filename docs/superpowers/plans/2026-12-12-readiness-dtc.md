# Readiness/Emissions + DTC Descriptions Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add OBD-II Readiness/Emissions monitoring (Mode 01 PID 0x01) and Swedish DTC descriptions lookup to the application.

**Architecture:** New `ReadinessService` reads Mode 01 PID 0x01 (readiness bitmap + MIL + DTC-count). Static `DtcCatalogue` provides Swedish descriptions for ~200 P-codes. Integrated into OBD-II tab (new Readiness sub-tab), Diagnostics, and Auto-Scan report.

**Tech Stack:** .NET 10, WPF, CommunityToolkit.Mvvm, xUnit, .NET 10.0-windows

**Spec:** `docs/superpowers/specs/2026-12-12-readiness-dtc-design.md`

## Global Constraints
- Read-only: no Mode 04/clear DTC, no programming/coding/actuator/security-access
- UDS only 0x22 RDBI and 0x19 0x02; OBD-II Mode 01/02/03/07/09
- No invented values: unsupported → "Stöds ej", timeout → "Fel", no session → "Frånkopplad"
- Serialised requests (existing gate in LiveDataService)
- Swedish UI (sv-SE)
- TreatWarningsAsErrors=true → Release build 0 warnings
- AudiAI.Core no project/package refs
- Full test suite green
- Commit per task; push master and master:main
- Reply in Swedish

## Review Focus
1. **Readiness PID 0x01 decoding** – 4 bytes bitmap + MIL bit + DTC-count; test: stub 4-byte response, verify 11 monitors parsed correctly
2. **MIL status** – bit 7 of byte 0; test: MIL on/off correctly reflected
3. **DTC-count from PID 0x01** – byte 1 bits 0-6; test: count matches Mode 03 result
4. **DTC catalogue coverage** – ~200 P-codes; test: common codes (P0171, P0300, P0420) return Swedish text
5. **Missing DTC code handling** – unknown code returns "Okänd felkod"; test: P9999 → "Okänd felkod"

---

### Task 1: Models (ReadinessModels.cs, DtcCatalogue.cs)

**Files:**
- Create: `src/AudiAI.Core/Models/ReadinessModels.cs`
- Create: `src/AudiAI.Core/Models/DtcCatalogue.cs`
- Test: `tests/AudiAI.Tests/Models/ReadinessModelsTests.cs`
- Test: `tests/AudiAI.Tests/Models/DtcCatalogueTests.cs`

**Interfaces:**
- Produces: `ReadinessMonitor`, `ReadinessResult`, `DtcCatalogue.Lookup(string)`

- [ ] **Step 1: Write failing test**

```csharp
[Fact]
public void ReadinessResult_ParsesPid01Response_Correctly()
{
    // PID 0x01 response: 41 01 [byte0] [byte1] [byte2] [byte3]
    // byte0 bit7 = MIL, bits0-6 = DTC-count
    // byte1-3 = readiness bitmap (32 monitors, 11 standard)
    var bytes = new byte[] { 0x41, 0x01, 0x80, 0x05, 0x00, 0x00 }; // MIL=1, 5 DTCs, some monitors
    var result = ReadinessParser.Parse(bytes);
    
    Assert.True(result.MilOn);
    Assert.Equal(5, result.DtcCount);
    Assert.Equal(11, result.Monitors.Count); // 11 standard monitors
}

[Fact]
public void DtcCatalogue_Lookup_ReturnsSwedishDescription()
{
    Assert.Equal("System för fattig/rik på bank 1", DtcCatalogue.Lookup("P0171"));
    Assert.Equal("Okänd felkod", DtcCatalogue.Lookup("P9999"));
}
```

- [ ] **Step 2: Run test to verify it fails**
Run: `dotnet test tests/AudiAI.Tests/Models/ReadinessModelsTests.cs -c Release --filter ReadinessResult_ParsesPid01Response_Correctly`
Expected: FAIL (types not defined)

- [ ] **Step 3: Implement models in `src/AudiAI.Core/Models/ReadinessModels.cs` and `DtcCatalogue.cs`**

```csharp
// ReadinessModels.cs
public readonly record struct ReadinessMonitor(string Name, bool Supported, bool Tested);
public readonly record struct ReadinessResult(IReadOnlyList<ReadinessMonitor> Monitors, bool MilOn, int DtcCount);
public static class ReadinessParser {
    public static ReadinessResult Parse(byte[] pid01Response) { ... }
}

// DtcCatalogue.cs
public static class DtcCatalogue {
    public static string Lookup(string code) => _map.TryGetValue(code, out var d) ? d : "Okänd felkod";
    private static readonly Dictionary<string, string> _map = new() { {"P0171", "System för fattig/rik på bank 1"}, ... };
}
```

- [ ] **Step 4: Run test to verify it passes**
Run: `dotnet test ...`
Expected: PASS

- [ ] **Step 5: Commit**
```bash
git add src/AudiAI.Core/Models/ReadinessModels.cs src/AudiAI.Core/Models/DtcCatalogue.cs tests/AudiAI.Tests/Models/ReadinessModelsTests.cs tests/AudiAI.Tests/Models/DtcCatalogueTests.cs
git commit -m "feat: Readiness models + DTC catalogue (SV)"
```

---

### Task 2: ReadinessService

**Files:**
- Create: `src/AudiAI.Communication/ObdII/ReadinessService.cs`
- Test: `tests/AudiAI.Tests/ObdII/ReadinessServiceTests.cs`

**Interfaces:**
- Consumes: `LiveDataService` (via `IOBDIIClient` or direct `SendObdRequestAsync`)
- Produces: `Task<ReadinessResult> ReadReadinessAsync(canId, timeout, ct)`

- [ ] **Step 1: Write failing test**

```csharp
[Fact]
public async Task ReadReadinessAsync_ParsesPid01_ReturnsResult()
{
    var client = new FakeObdIIClient();
    client.QueueResponse("41 01 80 05 00 00"); // MIL=1, 5 DTCs
    var svc = new ReadinessService(client);
    
    var result = await svc.ReadReadinessAsync(0x7E0, TimeSpan.FromSeconds(5), CancellationToken.None);
    
    Assert.True(result.MilOn);
    Assert.Equal(5, result.DtcCount);
}
```

- [ ] **Step 2: Run test to verify it fails**
Run: `dotnet test ...`
Expected: FAIL

- [ ] **Step 3: Implement `ReadinessService` in `src/AudiAI.Communication/ObdII/ReadinessService.cs`**
- Constructor: `IOBDIIClient` (or use `IDiagnosticSessionManager` via `SendUdsRequestAsync` for UDS, but PID 0x01 is OBD-II)
- Actually, `ReadinessService` should use `LiveDataService` or `SessionObdIIClient` for OBD-II requests
- Method: `ReadReadinessAsync(int canId, TimeSpan timeout, CancellationToken)`
- Sends Mode 01 PID 0x01, parses response via `ReadinessParser.Parse`

- [ ] **Step 4: Run test to verify it passes**
Run: `dotnet test ...`
Expected: PASS

- [ ] **Step 5: Commit**
```bash
git add src/AudiAI.Communication/ObdII/ReadinessService.cs tests/AudiAI.Tests/ObdII/ReadinessServiceTests.cs
git commit -m "feat: ReadinessService reads PID 0x01"
```

---

### Task 4: View (ReadinessView.xaml + MainWindow tab)

**Files:**
- Create: `src/AudiAI.App/Views/ReadinessView.xaml`
- Create: `src/AudiAI.App/Views/ReadinessView.xaml.cs`
- Modify: `src/AudiAI.App/Views/ObdIIView.xaml` (add Readiness sub-tab OR add to MainWindow sidebar)
- Modify: `src/AudiAI.App/App.xaml.cs` (DI registration)

**Interfaces:**
- Consumes: `ReadinessViewModel`

- [ ] **Step 1: Implement XAML (DataGrid: Monitor, Stöds, Testad)**
```xml
<DataGrid ItemsSource="{Binding Monitors}" AutoGenerateColumns="False">
  <DataGrid.Columns>
    <DataGridTextColumn Header="Monitor" Binding="{Binding Name}" Width="*"/>
    <DataGridTextColumn Header="Stöds" Binding="{Binding Supported, Converter={StaticResource BoolToSv}}" Width="80"/>
    <DataGridTextColumn Header="Testad" Binding="{Binding Tested, Converter={StaticResource BoolToSv}}" Width="80"/>
  </DataGrid.Columns>
</DataGrid>
```

- [ ] **Step 2: Add to ObdIIView as sub-tab (TabControl) OR MainWindow sidebar**
- Simpler: add TabControl in ObdIIView with tabs "Live Data", "Readiness", "DTC"

- [ ] **Step 3: Register in DI (`App.xaml.cs`)**
```csharp
services.AddSingleton<ReadinessService>();
services.AddTransient<ReadinessViewModel>();
services.AddTransient<ReadinessView>();
```

- [ ] **Step 4: Manual smoke test**
Run app → Gränssnitt → Anslut VAS 6154 → OBD-II → Readiness-flik → Läs Readiness

- [ ] **Step 5: Commit**

---

### Task 5: Integration – DTC descriptions in Diagnostics, OBD-II, Auto-Scan

**Files:**
- Modify: `src/AudiAI.App/ViewModels/DiagnosticsViewModel.cs` (DtcCatalogue.Lookup)
- Modify: `src/AudiAI.App/ViewModels/ObdIIViewModel.cs` (DtcCatalogue.Lookup in DTC-lista)
- Modify: `src/AudiAI.App/ViewModels/AutoScanViewModel.cs` (DtcCatalogue.Lookup in rapport)
- Modify: `src/AudiAI.App/Views/DiagnosticsView.xaml` (visa beskrivning)
- Modify: `src/AudiAI.App/Views/ObdIIView.xaml` (visa beskrivning i DTC-lista)
- Modify: `src/AudiAI.App/Views/AutoScanView.xaml` (visa beskrivning i rapport)

**Interfaces:**
- Consumes: `DtcCatalogue.Lookup`

- [ ] **Step 1: Update ViewModels to include beskrivning**
```csharp
// DiagnosticsViewModel: DtcRecord extends with Beskrivning property
// ObdIIViewModel: DtcRecord extends with Beskrivning
// AutoScanViewModel: AutoScanEcuResult extends with DtcBeskrivningar
```

- [ ] **Step 2: Update Views to show beskrivning column**
- [ ] **Step 3: Commit**

---

### Task 6: Final verification

- [ ] `dotnet build AudiAIDiagnostic.sln -c Release` → 0 warnings
- [ ] `dotnet test AudiAIDiagnostic.sln -c Release` → all green
- [ ] Manual test with VAS 6154: Readiness + DTC descriptions visible
- [ ] `git add -A && git commit --no-gpg-sign -m "feat: Readiness + DTC descriptions (SV)"`
- [ ] `git push origin master && git push origin master:main`