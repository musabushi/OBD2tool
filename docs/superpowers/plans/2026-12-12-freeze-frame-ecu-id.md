# Freeze Frame (Mode 02) + ECU Identification (UDS 0x22 F190-F199) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add Freeze Frame (Mode 02 PID data per DTC) and ECU Identification (UDS 0x22 F190-F199) to the application.

**Architecture:** New `FreezeFrameService` reads Mode 02 PID data per DTC via `IOBDIIClient`. New `EcuIdentificationService` reads UDS DIDs F190-F199 via `UdsService`. Both integrated into existing UI (OBD-II tab sub-tab, Diagnostics tab panel, Auto-Scan report).

**Tech Stack:** .NET 10, WPF, CommunityToolkit.Mvvm, xUnit, .NET 10.0-windows

**Spec:** `docs/superpowers/specs/2026-12-12-freeze-frame-ecu-id-design.md`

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
1. **Freeze Frame DTC-index mapping** – Mode 02 uses DTC index from Mode 03/07 list; test: stub returns freeze frame for index 0, verify correct PID values decoded
2. **PID decoding for Mode 02** – reuses `ObdIIProtocol.DecodeSensorValue`; test: verify RPM, coolant temp, MAP decoded correctly from raw bytes
3. **ECU DID F190-F199 reading** – sequential 0x22 reads; test: stub UdsService returns known values, verify all 10 DIDs parsed
4. **Missing DID handling** – unsupported DID → "Stöds ej"; test: stub returns unsupported for F195, verify fallback text
5. **Auto-Scan report integration** – ECU identification included in report; test: verify report contains VIN, manufacturer, SW/HW versions

---

### Task 1: Models (FreezeFrameModels.cs, EcuIdentificationModels.cs)

**Files:**
- Create: `src/AudiAI.Core/Models/FreezeFrameModels.cs`
- Create: `src/AudiAI.Core/Models/EcuIdentificationModels.cs`
- Test: `tests/AudiAI.Tests/Models/FreezeFrameModelsTests.cs`
- Test: `tests/AudiAI.Tests/Models/EcuIdentificationModelsTests.cs`

**Interfaces:**
- Produces: `FreezeFrameData`, `FreezeFramePid`, `EcuIdentification` records

- [ ] **Step 1: Write failing test**

```csharp
[Fact]
public void FreezeFrameData_CanBeCreated_WithAllFields()
{
    var pids = new[]
    {
        new FreezeFramePid(0x0C, "Motorvarvtal", 2500.0, "rpm", "PID 0x0C"),
        new FreezeFramePid(0x05, "Kylvätsketemperatur", 95.0, "°C", "PID 0x05"),
    };
    var data = new FreezeFrameData("P0301", pids);

    Assert.Equal("P0301", data.DtcCode);
    Assert.Equal(2, data.PidValues.Count);
    Assert.Equal(0x0C, data.PidValues[0].Pid);
    Assert.Equal(2500.0, data.PidValues[0].Value);
}

[Fact]
public void EcuIdentification_CanBeCreated_WithAllFields()
{
    var id = new EcuIdentification(
        Vin: "WAUZZZ8P17A123456",
        Manufacturer: "Volkswagen AG",
        EcuSwVersion: "01.23.45",
        SystemName: "Motorelektronik",
        SystemSupplier: "Bosch",
        EcuHwVersion: "HW 1.0",
        EcuSwVersionDetailed: "01.23.45.6789",
        EcuSerial: "1234567890",
        EcuSwDate: "2023-01-15",
        EcuHwDate: "2022-06-10");

    Assert.Equal("WAUZZZ8P17A123456", id.Vin);
    Assert.Equal("Volkswagen AG", id.Manufacturer);
    Assert.Equal("Motorelektronik", id.SystemName);
}
```

- [ ] **Step 2: Run test to verify it fails**
Run: `dotnet test tests/AudiAI.Tests/Models/FreezeFrameModelsTests.cs -c Release --filter FreezeFrameData_CanBeCreated_WithAllFields`
Expected: FAIL (types not defined)

- [ ] **Step 3: Implement models in `src/AudiAI.Core/Models/FreezeFrameModels.cs` and `EcuIdentificationModels.cs`**

```csharp
// FreezeFrameModels.cs
public readonly record struct FreezeFramePid(byte Pid, string Name, double Value, string Unit, string Source);
public readonly record struct FreezeFrameData(string DtcCode, IReadOnlyList<FreezeFramePid> PidValues);

// EcuIdentificationModels.cs
public readonly record struct EcuIdentification(
    string Vin,
    string Manufacturer,
    string EcuSwVersion,
    string SystemName,
    string SystemSupplier,
    string EcuHwVersion,
    string EcuSwVersionDetailed,
    string EcuSerial,
    string EcuSwDate,
    string EcuHwDate);
```

- [ ] **Step 4: Run test to verify it passes**
Run: `dotnet test ...`
Expected: PASS

- [ ] **Step 5: Commit**
```bash
git add src/AudiAI.Core/Models/FreezeFrameModels.cs src/AudiAI.Core/Models/EcuIdentificationModels.cs tests/AudiAI.Tests/Models/FreezeFrameModelsTests.cs tests/AudiAI.Tests/Models/EcuIdentificationModelsTests.cs
git commit -m "feat: Freeze Frame + ECU Identification models"
```

---

### Task 2: FreezeFrameService (Mode 02 PID reading)

**Files:**
- Create: `src/AudiAI.Communication/ObdII/FreezeFrameService.cs`
- Test: `tests/AudiAI.Tests/ObdII/FreezeFrameServiceTests.cs`

**Interfaces:**
- Consumes: `IOBDIIClient` (Mode 02 PID reads), `ILogger`
- Produces: `Task<ReadResult<FreezeFrameData>> ReadFreezeFrameAsync(dtcIndex, canId, timeout, ct)`

- [ ] **Step 1: Write failing test**

```csharp
[Fact]
public async Task ReadFreezeFrameAsync_ReadsMode02Pids_ReturnsDecodedValues()
{
    var client = new FakeObdIIClient();
    // Mode 02 PID 0x0C (RPM) = 0x09C4 (2500 rpm * 4 = 10000 = 0x2710 -> bytes 0x27 0x10)
    // Mode 02 PID 0x05 (Coolant) = 0x5F (95°C + 40 = 135 = 0x87)
    client.QueueMode02Response(0, new Dictionary<byte, byte[]>
    {
        [0x0C] = new byte[] { 0x27, 0x10 }, // RPM = 2500
        [0x05] = new byte[] { 0x87 },       // Coolant = 95°C
    });
    var logger = new Mock<ILogger<FreezeFrameService>>();
    var svc = new FreezeFrameService(client, logger.Object);

    var result = await svc.ReadFreezeFrameAsync(dtcIndex: 0, canId: 0x7E0, CancellationToken.None);

    Assert.Equal(ReadingStatus.Live, result.Status);
    Assert.Equal("P0301", result.Value.DtcCode);
    Assert.Equal(2, result.Value.PidValues.Count);
    var rpm = result.Value.PidValues.First(p => p.Pid == 0x0C);
    Assert.Equal(2500.0, rpm.Value);
    Assert.Equal("rpm", rpm.Unit);
}
```

- [ ] **Step 2: Run test to verify it fails**
Run: `dotnet test ...`
Expected: FAIL

- [ ] **Step 3: Implement `FreezeFrameService` in `src/AudiAI.Communication/ObdII/FreezeFrameService.cs`**
- Uses `IOBDIIClient` + `ObdIIProtocol` + `ObdSensorCatalogue` for standard PIDs
- Reads standard freeze frame PIDs: 0x0C (RPM), 0x05 (Coolant), 0x0F (IAT), 0x0B (MAP), 0x0D (Speed), 0x0B (Load), 0x11 (Throttle), 0x10 (MAF), 0x14/0x15 (O2), 0x42 (Voltage)
- DTC-index maps to Mode 02 frame number (0 = first DTC, etc.)

- [ ] **Step 4: Run test to verify it passes**
Run: `dotnet test ...`
Expected: PASS

- [ ] **Step 5: Commit**
```bash
git add src/AudiAI.Communication/ObdII/FreezeFrameService.cs tests/AudiAI.Tests/ObdII/FreezeFrameServiceTests.cs
git commit -m "feat: FreezeFrameService reads Mode 02 PID data per DTC"
```

---

### Task 3: EcuIdentificationService (UDS 0x22 F190-F199)

**Files:**
- Create: `src/AudiAI.Communication/Uds/EcuIdentificationService.cs`
- Test: `tests/AudiAI.Tests/Uds/EcuIdentificationServiceTests.cs`

**Interfaces:**
- Consumes: `UdsService` (ReadDataByIdentifier), `ILogger`
- Produces: `Task<EcuIdentification> ReadEcuIdentificationAsync(canId, timeout, ct)`

- [ ] **Step 1: Write failing test**

```csharp
[Fact]
public async Task ReadEcuIdentificationAsync_ReadsAll10Dids_ReturnsPopulatedRecord()
{
    var uds = new FakeUdsService();
    uds.StubDid(0xF190, "WAUZZZ8P17A123456");
    uds.StubDid(0xF191, "Volkswagen AG");
    uds.StubDid(0xF192, "01.23.45");
    uds.StubDid(0xF193, "Motorelektronik");
    uds.StubDid(0xF194, "Bosch");
    uds.StubDid(0xF195, "HW 1.0");
    uds.StubDid(0xF196, "01.23.45.6789");
    uds.StubDid(0xF197, "1234567890");
    uds.StubDid(0xF198, "2023-01-15");
    uds.StubDid(0xF199, "2022-06-10");

    var logger = new Mock<ILogger<EcuIdentificationService>>();
    var svc = new EcuIdentificationService(uds, logger.Object);

    var result = await svc.ReadEcuIdentificationAsync(canId: 0x7E0, CancellationToken.None);

    Assert.Equal("WAUZZZ8P17A123456", result.Vin);
    Assert.Equal("Volkswagen AG", result.Manufacturer);
    Assert.Equal("01.23.45", result.EcuSwVersion);
    Assert.Equal("Motorelektronik", result.SystemName);
    Assert.Equal("Bosch", result.SystemSupplier);
    Assert.Equal("HW 1.0", result.EcuHwVersion);
    Assert.Equal("01.23.45.6789", result.EcuSwVersionDetailed);
    Assert.Equal("1234567890", result.EcuSerial);
    Assert.Equal("2023-01-15", result.EcuSwDate);
    Assert.Equal("2022-06-10", result.EcuHwDate);
}

[Fact]
public async Task ReadEcuIdentificationAsync_UnsupportedDid_ReturnsStodEj()
{
    var uds = new FakeUdsService();
    uds.StubDid(0xF190, "WAUZZZ8P17A123456");
    uds.StubDid(0xF195, ReadingStatus.Unsupported); // HW version unsupported

    var logger = new Mock<ILogger<EcuIdentificationService>>();
    var svc = new EcuIdentificationService(uds, logger.Object);

    var result = await svc.ReadEcuIdentificationAsync(canId: 0x7E0, CancellationToken.None);

    Assert.Equal("WAUZZZ8P17A123456", result.Vin);
    Assert.Equal("Stöds ej", result.EcuHwVersion);
}
```

- [ ] **Step 2: Run test to verify it fails**
Run: `dotnet test ...`
Expected: FAIL

- [ ] **Step 3: Implement `EcuIdentificationService` in `src/AudiAI.Communication/Uds/EcuIdentificationService.cs`**
- Uses `UdsService.ReadDataByIdentifier` for DIDs F190-F199
- Sequential reads with timeout
- Maps unsupported → "Stöds ej"

- [ ] **Step 4: Run test to verify it passes**
Run: `dotnet test ...`
Expected: PASS

- [ ] **Step 5: Commit**
```bash
git add src/AudiAI.Communication/Uds/EcuIdentificationService.cs tests/AudiAI.Tests/Uds/EcuIdentificationServiceTests.cs
git commit -m "feat: EcuIdentificationService reads UDS DIDs F190-F199"
```

---

### Task 4: ViewModels (FreezeFrameViewModel, EcuIdentificationViewModel)

**Files:**
- Create: `src/AudiAI.App/ViewModels/FreezeFrameViewModel.cs`
- Create: `src/AudiAI.App/ViewModels/EcuIdentificationViewModel.cs`
- Test: `tests/AudiAI.Tests/ViewModels/FreezeFrameViewModelTests.cs`
- Test: `tests/AudiAI.Tests/ViewModels/EcuIdentificationViewModelTests.cs`

**Interfaces:**
- FreezeFrameVM consumes: `FreezeFrameService`, `IOBDIIClient`, `IDiagnosticSessionManager`
- EcuID VM consumes: `EcuIdentificationService`, `UdsService`, `IDiagnosticSessionManager`

- [ ] **Step 1: Write failing tests** (similar pattern to ReadinessViewModel)
- [ ] **Step 2: Implement ViewModels**
- FreezeFrameVM: select DTC from list → ReadFreezeFrameAsync → ObservableCollection<FreezeFramePidViewModel>
- EcuID VM: when ECU selected in Diagnostik → ReadEcuIdentificationAsync → populate properties
- [ ] **Step 3: Run tests, commit**

---

### Task 5: Views (FreezeFrameView, EcuIdentificationView) + UI Integration

**Files:**
- Create: `src/AudiAI.App/Views/FreezeFrameView.xaml` + `.cs`
- Create: `src/AudiAI.App/Views/EcuIdentificationView.xaml` + `.cs`
- Modify: `src/AudiAI.App/Views/ObdIIView.xaml` (add Freeze Frame sub-tab)
- Modify: `src/AudiAI.App/Views/DiagnosticsView.xaml` (add ECU Info panel)
- Modify: `src/AudiAI.App/Views/AutoScanView.xaml` (ECU ID in report)
- Modify: `src/AudiAI.App/App.xaml.cs` (DI registration)
- Modify: `src/AudiAI.App/ViewModels/ObdIIViewModel.cs` (Freeze Frame sub-tab VM)
- Modify: `src/AudiAI.App/ViewModels/DiagnosticsViewModel.cs` (ECU Info panel)
- Modify: `src/AudiAI.App/ViewModels/AutoScanViewModel.cs` (ECU ID in report)

- [ ] **Step 1: Implement Views (XAML + code-behind)**
- FreezeFrameView: DataGrid (PID, Namn, Värde, Enhet, Källa)
- EcuIdentificationView: Grid with labels for each DID
- ObdIIView: TabControl with "Live Data", "Readiness", "Freeze Frame"
- DiagnosticsView: Expander "ECU Information" under DTC list
- AutoScanView: Expand report to include ECU ID per ECU

- [ ] **Step 2: Register in DI (`App.xaml.cs`)**
```csharp
services.AddSingleton<FreezeFrameService>();
services.AddSingleton<EcuIdentificationService>();
services.AddTransient<FreezeFrameViewModel>();
services.AddTransient<EcuIdentificationViewModel>();
services.AddTransient<FreezeFrameView>();
services.AddTransient<EcuIdentificationView>();
```

- [ ] **Step 3: Manual smoke test**
- [ ] **Step 4: Commit**

---

### Task 6: Integration + Auto-Scan Report Enhancement

**Files:**
- Modify: `src/AudiAI.Communication/Uds/AutoScanService.cs` (call EcuIdentificationService per ECU)
- Modify: `src/AudiAI.App/ViewModels/AutoScanViewModel.cs` (include ECU ID in report)
- Test: `tests/AudiAI.Tests/Integration/AutoScanWithEcuIdTests.cs`

- [ ] **Step 1: Update AutoScanService** to call `EcuIdentificationService` after successful connect per ECU
- [ ] **Step 2: Update report generation** to include ECU identification per ECU
- [ ] **Step 3: Write integration test**
- [ ] **Step 4: Commit**

---

### Task 7: Final Verification

- [ ] `dotnet build AudiAIDiagnostic.sln -c Release` → 0 warnings
- [ ] `dotnet test AudiAIDiagnostic.sln -c Release` → all green
- [ ] Manual test with VAS 6154: Freeze Frame + ECU ID visible
- [ ] `git add -A && git commit --no-gpg-sign -m "feat: Freeze Frame (Mode 02) + ECU Identification (UDS F190-F199)"`
- [ ] `git push origin master && git push origin master:main`