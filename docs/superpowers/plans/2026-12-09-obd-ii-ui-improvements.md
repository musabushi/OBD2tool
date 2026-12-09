# OBD-II UI-förbättringar Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add more Mode 01 PIDs, a structured OBD-II measurement table view, and JSON persistence of measurements to the AUDI AI DIAGNOSTIC app.

**Architecture:** ObdSensorCatalogue gains new PID definitions; ObdIIViewModel exposes ObservableCollection<SensorReading> and commands to read PIDs; ObdIIView binds a DataGrid to measurements; each reading is appended to a JSON file in %LOCALAPPDATA%\AudiAIDiagnostic\.

**Tech Stack:** .NET 10, WPF, CommunityToolkit.Mvvm, System.Text.Json, AudiAI.Core, AudiAI.Vehicle, AudiAI.Communication

**Spec:** docs/superpowers/specs/2026-12-09-obd-ii-ui-improvements-design.md

## Global Constraints

- AudiAI.Core has no project or package references (from project rules)
- No library references WPF or the application layer
- All hardware communication stays outside AudiAI.App
- Read-only safety: no Mode 04 clearDTC, no ECU programming, no actuator activation
- Swedish UI strings; .NET 10; TreatWarningsAsErrors=true

## Review Focus

- Sensor reading with zero data bytes should not crash DecodePidValue
- Negative OBD-II response (0x7F) from ECU should surface as error text, not crash
- Saving a measurement when measurements directory does not exist should create it
- Reading a PID when no session is open should show honest error text, not crash
- Duplicate PID definitions in catalogue should be caught by test

---

### Task 1: Add new PIDs to ObdSensorCatalogue

**Files:**
- Modify: src/AudiAI.Vehicle/ObdSensorCatalogue.cs
- Test: tests/AudiAI.Tests/VehicleProfileTests.cs (add PID catalogue test)

**Interfaces:**
- Consumes: SensorDefinition record (AudiAI.Core.Models)
- Produces: ObdSensorCatalogue.Create() returns IReadOnlyList<SensorDefinition> with 6 additional PIDs

- [ ] **Step 1: Write the failing test**

```csharp
[Fact]
public void ObdSensorCatalogue_ContainsExpectedPids()
{
    var catalogue = ObdSensorCatalogue.Create();
    Assert.Contains(catalogue, s => s.Key == "engine.air.fuel.ratio");
    Assert.Contains(catalogue, s => s.Key == "engine.fuel.pressure");
    Assert.Contains(catalogue, s => s.Key == "engine.egr.error");
    Assert.Contains(catalogue, s => s.Key == "engine.fuel.level");
    Assert.Contains(catalogue, s => s.Key == "engine.transmission.temperature");
    Assert.Contains(catalogue, s => s.Key == "engine.driveshaft.speed");
}
```

- [ ] **Step 2: Run test to verify it fails**

Run: `dotnet test tests/AudiAI.Tests/AudiAI.Tests.csproj -c Release --nologo --filter "FullyQualifiedName~ObdSensorCatalogue"`
Expected: FAIL with compile error or missing keys

- [ ] **Step 3: Implement PIDs in ObdSensorCatalogue**

Add 6 new SensorDefinition entries to ObdSensorCatalogue.Create() with keys: engine.air.fuel.ratio (PID 0x24), engine.fuel.pressure (PID 0x26), engine.egr.error (PID 0x29), engine.fuel.level (PID 0x2F), engine.transmission.temperature (PID 0x31), engine.driveshaft.speed (PID 0x5C). Use correct scale/offset per J1979.

- [ ] **Step 4: Run test to verify it passes**

Run: `dotnet test tests/AudiAI.Tests/AudiAI.Tests.csproj -c Release --nologo --filter "FullyQualifiedName~ObdSensorCatalogue"`
Expected: PASS

- [ ] **Step 5: Commit**

```bash
git add src/AudiAI.Vehicle/ObdSensorCatalogue.cs tests/AudiAI.Tests/VehicleProfileTests.cs
git commit -m "feat: add more OBD-II Mode 01 PIDs to catalogue"
```

---

### Task 2: Create ObdIIViewModel with measurement collection and commands

**Files:**
- Create: src/AudiAI.App/ViewModels/ObdIIViewModel.cs
- Test: tests/AudiAI.Tests/ObdII/ObdIIViewModelTests.cs

**Interfaces:**
- Consumes: IOBDIIClient (AudiAI.Core.Abstractions), ObdSensorCatalogue (AudiAI.Vehicle)
- Produces: ObdIIViewModel class with ObservableCollection<SensorReading>, CanSendObdII, ReadPidCommand, ReadAllSupportedCommand, SaveMeasurementsCommand, ObdIIResponseText

- [ ] **Step 1: Write the failing test**

```csharp
[Fact]
public async Task ObdIIViewModel_ReadPid_AddsMeasurement()
{
    var fakeClient = new FakeObdIIClient();
    fakeClient.Responses[new ObdIIRequest(0x01, 0x0C)] = new ObdIIResponse(0x41, 0x0C, [0x0B, 0x2B]);
    var vm = new ObdIIViewModel(fakeClient);
    var sensor = new SensorDefinition { Key = "engine.rpm", DisplayName = "Motorvarvtal", Unit = "rpm", ObdPid = 0x0C, Scale = 0.25, Offset = 0 };

    await vm.ReadPidCommand.ExecuteAsync(sensor);

    Assert.Single(vm.Measurements);
    Assert.Equal("engine.rpm", vm.Measurements[0].Key);
    Assert.Equal(714.75, vm.Measurements[0].Value, 2);
}
```

- [ ] **Step 2: Run test to verify it fails**

Run: `dotnet test tests/AudiAI.Tests/AudiAI.Tests.csproj -c Release --nologo --filter "FullyQualifiedName~ObdIIViewModel"`
Expected: FAIL with compile error (ObdIIViewModel does not exist)

- [ ] **Step 3: Implement ObdIIViewModel**

Create src/AudiAI.App/ViewModels/ObdIIViewModel.cs with:
- ObservableCollection<SensorReading> Measurements
- CanSendObdII property (true when a session is open via IOBDIIClient.IsOpen)
- ReadPidCommand(SensorDefinition) → calls _client.SendRequestAsync → decodes via ObdIIProtocol → adds SensorReading
- ReadAllSupportedCommand → reads supported PIDs bitmap, then reads each supported PID from catalogue
- SaveMeasurementsCommand → serializes Measurements to JSON file
- ObdIIResponseText for error/success messages

- [ ] **Step 4: Run test to verify it passes**

Run: `dotnet test tests/AudiAI.Tests/AudiAI.Tests.csproj -c Release --nologo --filter "FullyQualifiedName~ObdIIViewModel"`
Expected: PASS

- [ ] **Step 5: Commit**

```bash
git add src/AudiAI.App/ViewModels/ObdIIViewModel.cs tests/AudiAI.Tests/ObdII/ObdIIViewModelTests.cs
git commit -m "feat: add ObdIIViewModel with measurement collection"
```

---

### Task 3: Create ObdIIView XAML with DataGrid and sensor buttons

**Files:**
- Create: src/AudiAI.App/Views/ObdIIView.xaml
- Modify: src/AudiAI.App/MainViewModel.cs (add ObdII page to navigation)

**Interfaces:**
- Consumes: ObdIIViewModel (data context)
- Produces: XAML view with DataGrid bound to Measurements, buttons bound to commands

- [ ] **Step 1: Write XAML view**

Create src/AudiAI.App/Views/ObdIIView.xaml with:
- DataGrid bound to Measurements (columns: Key, DisplayName, Value, Unit, RecordedUtc)
- StackPanel of buttons bound to ReadPidCommand with CommandParameter per sensor
- TextBlock bound to ObdIIResponseText
- "Spara mätningar" button bound to SaveMeasurementsCommand

- [ ] **Step 2: Add ObdII page to MainViewModel navigation**

Modify src/AudiAI.App/MainViewModel.cs to add ObdIIViewModel page.

- [ ] **Step 3: Build and verify XAML compiles**

Run: `dotnet build AudiAIDiagnostic.sln -c Release --nologo`
Expected: 0 errors, 0 warnings

- [ ] **Step 4: Commit**

```bash
git add src/AudiAI.App/Views/ObdIIView.xaml src/AudiAI.App/MainViewModel.cs
git commit -m "feat: add ObdII view with measurement table"
```

---

### Task 4: Register ObdIIViewModel in DI and add JSON persistence

**Files:**
- Modify: src/AudiAI.App/App.xaml.cs (DI registration)
- Modify: src/AudiAI.App/ViewModels/ObdIIViewModel.cs (add JSON persistence)

**Interfaces:**
- Consumes: AppSettingsService or AppPaths for log directory
- Produces: ObdIIViewModel registered as singleton; SaveMeasurementsCommand writes JSON

- [ ] **Step 1: Implement JSON persistence in ObdIIViewModel**

Add SaveMeasurementsCommand that serializes Measurements to System.Text.Json and writes to %LOCALAPPDATA%\AudiAIDiagnostic\obdii-mätningar-YYYYMMDD.json. Create directory if missing.

- [ ] **Step 2: Register ObdIIViewModel in App.xaml.cs DI**

Add services.AddSingleton<ObdIIViewModel>(); and add to navigation in MainViewModel.

- [ ] **Step 3: Build and test**

Run: `dotnet build AudiAIDiagnostic.sln -c Release --nologo`
Run: `dotnet test AudiAIDiagnostic.sln -c Release --nologo`
Expected: 0 errors, 0 warnings, all tests pass

- [ ] **Step 4: Commit**

```bash
git add src/AudiAI.App/App.xaml.cs src/AudiAI.App/ViewModels/ObdIIViewModel.cs
git commit -m "feat: register ObdIIViewModel in DI and add JSON persistence"
```

---

### Task 5: End-to-end verification with simluated ECU

**Files:**
- Test: tests/AudiAI.Tests/ObdII/ObdIIE2ETests.cs

**Interfaces:**
- Consumes: SimulatedPassThru (AudiAI.Communication.Bridge), ObdIIViewModel
- Produces: End-to-end test reading PIDs through simulated ECU → ViewModel → UI state

- [ ] **Step 1: Write E2E test**

```csharp
[Fact]
public async Task ObdII_E2E_ReadPidThroughSimulatedEcu()
{
    var ecu = new SimulatedPassThru(attached: true);
    var deviceId = ecu.Open(null);
    var channelId = ecu.Connect(deviceId, "iso15765", 500_000);
    var client = new ObdIIClient(new BridgeClient(...), channelId); // or mock
    var vm = new ObdIIViewModel(client);
    await vm.ReadPidCommand.ExecuteAsync(new SensorDefinition { ... });
    Assert.Single(vm.Measurements);
}
```

Simplify: use fake IOBDIIClient that returns valid ObdIIResponse for RPM PID.

- [ ] **Step 2: Run full test suite**

Run: `dotnet test AudiAIDiagnostic.sln -c Release --nologo`
Expected: all tests pass, 0 failures

- [ ] **Step 3: Commit**

```bash
git add tests/AudiAI.Tests/ObdII/ObdIIE2ETests.cs
git commit -m "test: add end-to-end OBD-II measurement test"
```

---

Plan complete and saved to `docs/superpowers/plans/2026-12-09-obd-ii-ui-improvements.md`. Please review the plan. Does it capture what you want?

For execution, I recommend **Native** (I implement every task myself in this session, then one fresh reviewer checks the whole branch). The tasks have clear interfaces between them and the changes are localized. Does this work for you?
