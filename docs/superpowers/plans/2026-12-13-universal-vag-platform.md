# Universal VAG Diagnostic Platform Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Transform DiagCore AI from Audi A3-specific to a universal VAG platform with no default vehicle, automatic identification via open session, and manual multi-brand selection.

**Architecture:** Add VehicleSelection page (Identify/Select tabs), make SelectedProfile nullable, update Dashboard/Vehicle views for disconnected state, wire through MainViewModel and DI. No changes to communication layer.

**Tech Stack:** .NET 10, WPF, CommunityToolkit.Mvvm, DI in App.xaml.cs, xUnit tests

**Spec:** `docs/superpowers/specs/2026-12-13-universal-vag-platform-design.md`

## Global Constraints

- .NET 10 / WPF / CommunityToolkit.Mvvm
- Existing DI pattern in `App.xaml.cs` must be followed
- `VehicleProfile` record in `AudiAI.Core.Models` unchanged
- `VehicleProfileRegistry` remains single source of truth for profiles
- Tests must pass (523 currently, will add more)
- No physical hardware access
- No merge/push
- Preserve dark/light themes and SV/EN localization
- Do not modify diagnostic communication implementations

## Review Focus

1. **Null profile at startup** — Registry starts with `SelectedProfile == null`; test verifies
2. **Dashboard disconnected state** — Shows "No vehicle identified" not "Audi A3 8P"; test verifies
3. **Vehicle view empty state** — Shows "Select a vehicle" not Audi specs; test verifies
4. **No silent fallback** — Nowhere auto-sets Audi A3 without user action
5. **Localization parity** — Every new SV key has EN equivalent; test counts keys

---

### Task 1: Make VehicleProfileRegistry.SelectedProfile Nullable

**Files:**
- Modify: `src/AudiAI.App/Services/VehicleProfileRegistry.cs`
- Test: `tests/AudiAI.Tests/ViewModelTests.cs`

**Interfaces:**
- Consumes: None (foundational)
- Produces: `VehicleProfile? SelectedProfile` property, `CreateDefault()` returns registry with `null` profile

- [ ] **Step 1.1: Write failing test for null default profile**

```csharp
[Fact]
public void VehicleProfileRegistry_CreateDefault_HasNoSelectedProfile()
{
    var registry = VehicleProfileRegistry.CreateDefault();
    Assert.Null(registry.SelectedProfile);
    Assert.Equal(5, registry.Profiles.Count); // 5 catalog profiles
}
```

- [ ] **Step 1.2: Run test to verify it fails**

Run: `dotnet test tests/AudiAI.Tests/AudiAI.Tests.csproj -c Release --filter "FullyQualifiedName~VehicleProfileRegistry_CreateDefault_HasNoSelectedProfile" -v n`
Expected: FAIL (SelectedProfile is non-null Audi A3)

- [ ] **Step 3: Make SelectedProfile nullable in VehicleProfileRegistry.cs**

```csharp
[ObservableProperty]
private VehicleProfile? _selectedProfile;  // was: private VehicleProfile _selectedProfile;

public VehicleProfile? SelectedProfile { ... }  // getter returns nullable
```

In `CreateDefault()`: Remove line `registry.SelectedProfile = registry.Profiles[0];`

- [ ] **Step 4: Run test to verify it passes**

Run: `dotnet test tests/AudiAI.Tests/AudiAI.Tests.csproj -c Release --filter "FullyQualifiedName~VehicleProfileRegistry_CreateDefault_HasNoSelectedProfile" -v n`
Expected: PASS

- [ ] **Step 5: Commit**

```bash
git add src/AudiAI.App/Services/VehicleProfileRegistry.cs tests/AudiAI.Tests/ViewModelTests.cs
git commit -m "feat: make VehicleProfileRegistry.SelectedProfile nullable, no default selection"
```

---

### Task 2: Audit and Fix All Consumers of SelectedProfile

**Files:**
- Modify: `src/AudiAI.App/App.xaml.cs` (DI registration for VehicleProfile)
- Modify: `src/AudiAI.App/ViewModels/DashboardViewModel.cs`
- Modify: `src/AudiAI.App/ViewModels/VehicleViewModel.cs`
- Modify: `src/AudiAI.App/ViewModels/AiMechanicViewModel.cs` (check usage)
- Modify: `src/AudiAI.App/ViewModels/VagCatalogViewModel.cs` (check usage)
- Test: `tests/AudiAI.Tests/ViewModelTests.cs` (update test helpers)

**Interfaces:**
- Consumes: `VehicleProfile?` from registry
- Produces: Null-safe view models

- [ ] **Step 2.1: Update App.xaml.cs DI for VehicleProfile**

Change line 229 from:
```csharp
services.AddSingleton<VehicleProfile>(sp => sp.GetRequiredService<VehicleProfileRegistry>().SelectedProfile);
```
To a factory that handles null (or make DashboardViewModel take registry directly)

- [ ] **Step 2.2: Update DashboardViewModel to accept VehicleProfile?**

Change constructor to take `VehicleProfile?` and handle null in all computed properties

- [ ] **Step 2.3: Update VehicleViewModel to accept VehicleProfile? and registry**

Already takes registry, just needs null checks in Title/Subtitle/VinText/PlatformText/Sensors

- [ ] **Step 2.4: Check AiMechanicViewModel and VagCatalogViewModel for SelectedProfile usage**

Audit and fix null handling

- [ ] **Step 2.5: Update test helper CreateMain() to handle null profile**

- [ ] **Step 2.6: Run all tests to verify no regressions**

Run: `dotnet test tests/AudiAI.Tests/AudiAI.Tests.csproj -c Release -v n`
Expected: 523+ PASS

- [ ] **Step 2.7: Commit**

```bash
git add src/AudiAI.App/App.xaml.cs src/AudiAI.App/ViewModels/DashboardViewModel.cs src/AudiAI.App/ViewModels/VehicleViewModel.cs src/AudiAI.App/ViewModels/AiMechanicViewModel.cs src/AudiAI.App/ViewModels/VagCatalogViewModel.cs tests/AudiAI.Tests/ViewModelTests.cs
git commit -m "feat: fix all SelectedProfile consumers for nullable profile"
```

---

### Task 3: Update DashboardViewModel for Disconnected State

**Files:**
- Modify: `src/AudiAI.App/ViewModels/DashboardViewModel.cs`
- Modify: `src/AudiAI.App/Views/DashboardView.xaml`
- Modify: `src/AudiAI.App/Resources/Strings.resx`
- Modify: `src/AudiAI.App/Resources/Strings.en.resx`
- Test: `tests/AudiAI.Tests/ViewModelTests.cs`

**Interfaces:**
- Consumes: `VehicleProfile?`, `LocalizationService`
- Produces: `VehicleTitle`, `VehicleSubtitle`, `DrivetrainTitle`, `ProfileSourceText` for null state

- [ ] **Step 3.1: Add localization keys for disconnected state**

Add to both .resx files:
- `Dashboard_NoVehicleTitle` / `Dashboard_NoVehicleMessage`
- `Dashboard_IdentifyVehicle` / `Dashboard_SelectVehicle`
- `Dashboard_ProfileOverline` (already exists)

- [ ] **Step 3.2: Write failing test for Dashboard null profile**

```csharp
[Fact]
public void DashboardViewModel_NullProfile_ShowsDisconnectedState()
{
    var dashboard = new DashboardViewModel(null, null, new LocalizationService());
    Assert.Contains("No vehicle identified", dashboard.VehicleTitle);
    Assert.Contains("Identify", dashboard.VehicleSubtitle); // or similar
}
```

- [ ] **Step 3.3: Implement null handling in DashboardViewModel**

```csharp
public DashboardViewModel(VehicleProfile? profile, BatteryVoltageService? batteryVoltage = null, LocalizationService? localization = null)
{
    Profile = profile; // nullable
    ...
}

public string VehicleTitle => Profile is not null 
    ? $"{Profile.Manufacturer} {Profile.Model}" 
    : Text["Dashboard_NoVehicleTitle"];

public string VehicleSubtitle => Profile is not null
    ? $"{Profile.ModelYear} · {Profile.Engine} · {Profile.EngineCode}"
    : Text["Dashboard_NoVehicleMessage"];
```

- [ ] **Step 3.4: Update DashboardView.xaml for null profile**

Bind action buttons when profile is null (Identify Vehicle, Select Vehicle)

- [ ] **Step 3.5: Run tests to verify**

Run: `dotnet test tests/AudiAI.Tests/AudiAI.Tests.csproj -c Release --filter "FullyQualifiedName~DashboardViewModel_NullProfile" -v n`
Expected: PASS

- [ ] **Step 3.6: Commit**

```bash
git add src/AudiAI.App/ViewModels/DashboardViewModel.cs src/AudiAI.App/Views/DashboardView.xaml src/AudiAI.App/Resources/Strings.resx src/AudiAI.App/Resources/Strings.en.resx tests/AudiAI.Tests/ViewModelTests.cs
git commit -m "feat: dashboard disconnected state for null vehicle profile"
```

---

### Task 4: Update VehicleViewModel for Empty State

**Files:**
- Modify: `src/AudiAI.App/ViewModels/VehicleViewModel.cs`
- Modify: `src/AudiAI.App/Views/VehicleView.xaml`
- Modify: `src/AudiAI.App/Resources/Strings.resx`
- Modify: `src/AudiAI.App/Resources/Strings.en.resx`
- Test: `tests/AudiAI.Tests/ViewModelTests.cs`

**Interfaces:**
- Consumes: `VehicleProfileRegistry`, `LocalizationService`
- Produces: `Title`, `Subtitle`, `VinText`, `PlatformText`, `Sensors` for null profile

- [ ] **Step 4.1: Add localization keys**

- `Vehicle_NoVehicleTitle` / `Vehicle_NoVehicleMessage`

- [ ] **Step 4.2: Write failing test**

```csharp
[Fact]
public void VehicleViewModel_NullProfile_ShowsSelectPrompt()
{
    var registry = VehicleProfileRegistry.CreateDefault();
    registry.SelectedProfile = null; // explicitly null
    var vm = new VehicleViewModel(registry);
    Assert.Contains("No vehicle selected", vm.Title);
}
```

- [ ] **Step 4.3: Implement null handling in VehicleViewModel**

```csharp
public string Title => Profile is not null 
    ? $"{Profile.Manufacturer} {Profile.Model}" 
    : Text["Vehicle_NoVehicleTitle"];

public string Subtitle => Profile is not null
    ? $"{Profile.ModelYear} · {Profile.Engine} ({Profile.EngineCode})"
    : Text["Vehicle_NoVehicleMessage"];

public string VinText => Profile?.Vin ?? Text["Vehicle_VinNotRead"];

public string PlatformText => Profile?.Platform ?? "—";

private IReadOnlyList<SensorRowViewModel> BuildRows() =>
    Profile?.Sensors.Select(s => new SensorRowViewModel(s, Text)).ToList() ?? [];
```

- [ ] **Step 4.4: Update VehicleView.xaml for null profile**

Show "Select a vehicle" prompt with link to Vehicle Selection page

- [ ] **Step 4.5: Run tests**

Run: `dotnet test tests/AudiAI.Tests/AudiAI.Tests.csproj -c Release --filter "FullyQualifiedName~VehicleViewModel_NullProfile" -v n`
Expected: PASS

- [ ] **Step 4.6: Commit**

```bash
git add src/AudiAI.App/ViewModels/VehicleViewModel.cs src/AudiAI.App/Views/VehicleView.xaml src/AudiAI.App/Resources/Strings.resx src/AudiAI.App/Resources/Strings.en.resx tests/AudiAI.Tests/ViewModelTests.cs
git commit -m "feat: vehicle view empty state for null profile"
```

---

### Task 5: Create VehicleSelectionViewModel (Automatic Identification + Manual Selection)

**Files:**
- Create: `src/AudiAI.App/ViewModels/VehicleSelectionViewModel.cs`
- Create: `src/AudiAI.App/Views/VehicleSelectionView.xaml`
- Modify: `src/AudiAI.App/Resources/Strings.resx`
- Modify: `src/AudiAI.App/Resources/Strings.en.resx`
- Test: `tests/AudiAI.Tests/ViewModelTests.cs`

**Interfaces:**
- Consumes: `VehicleProfileRegistry`, `IDiagnosticSessionManager`, `LocalizationService`, `UdsService`/`EcuIdentificationService`/`IOBDIIClient`
- Produces: `IdentifyCommand`, `SelectProfileCommand`, `MatchedProfile`, `IdentificationState`

- [ ] **Step 5.1: Add all localization keys for Vehicle Selection**

(~25 keys per language - see spec for full list)

- [ ] **Step 5.2: Write failing tests**

```csharp
[Fact]
public void VehicleSelectionViewModel_AutomaticIdentification_RequiresSession()
{
    var vm = new VehicleSelectionViewModel(registry, null, null, null, null, loc);
    Assert.False(vm.CanIdentify); // no session manager
}

[Fact]
public async Task VehicleSelectionViewModel_ManualSelection_SetsProfile()
{
    var vm = new VehicleSelectionViewModel(registry, sessions, uds, obd, loc);
    vm.SelectProfileCommand.Execute(registry.Profiles[0]);
    Assert.Same(registry.Profiles[0], registry.SelectedProfile);
}
```

- [ ] **Step 5.3: Implement VehicleSelectionViewModel**

Key properties:
- `IdentificationState` enum: `Idle`, `ReadingVin`, `MatchFound`, `NoMatch`, `Error`
- `CanIdentify` → true when session manager available and has open session
- `IdentifyCommand` → reads VIN via UDS 0x22 F190, falls back to OBD-II Mode 09 PID 0x02
- `MatchedProfiles` → list of catalog profiles matching VIN prefix (WMI+VDS)
- `SelectProfileCommand` → sets `registry.SelectedProfile`
- `CatalogProfiles` → grouped by brand for manual selection
- Clear stale data when profile changes

- [ ] **Step 5.4: Create VehicleSelectionView.xaml**

Two tabs: "Identify Automatically" / "Select Manually"
- Identify tab: status, VIN display, match results, confirm button
- Select tab: searchable list grouped by brand, select button

- [ ] **Step 5.5: Run tests**

Run: `dotnet test tests/AudiAI.Tests/AudiAI.Tests.csproj -c Release --filter "FullyQualifiedName~VehicleSelectionViewModel" -v n`
Expected: PASS

- [ ] **Step 5.6: Commit**

```bash
git add src/AudiAI.App/ViewModels/VehicleSelectionViewModel.cs src/AudiAI.App/Views/VehicleSelectionView.xaml src/AudiAI.App/Resources/Strings.resx src/AudiAI.App/Resources/Strings.en.resx tests/AudiAI.Tests/ViewModelTests.cs
git commit -m "feat: vehicle selection page with automatic identification and manual catalog"
```

---

### Task 6: Wire Vehicle Selection into MainViewModel and Navigation

**Files:**
- Modify: `src/AudiAI.App/ViewModels/MainViewModel.cs`
- Modify: `src/AudiAI.App/App.xaml.cs` (DI registration)
- Test: `tests/AudiAI.Tests/ViewModelTests.cs`

**Interfaces:**
- Consumes: `VehicleSelectionViewModel`, `VehicleProfileRegistry`
- Produces: Navigation entry, `VehicleSummary` for null profile

- [ ] **Step 6.1: Register VehicleSelectionViewModel in App.xaml.cs**

Add to DI container with required services

- [ ] **Step 6.2: Add NavigationEntry in MainViewModel constructor**

```csharp
new("vehicleselection", "Nav_VehicleSelection", "\uE804", vehicleSelection, overview)
```

- [ ] **Step 6.3: Update VehicleSummary for null profile**

```csharp
VehicleSummary = _vehicleProfileRegistry.SelectedProfile is not null
    ? $"{_vehicleProfileRegistry.SelectedProfile.Manufacturer} {_vehicleProfileRegistry.SelectedProfile.Model} · {_vehicleProfileRegistry.SelectedProfile.EngineCode}"
    : Text["Shell_NoVehicleSelected"]; // new key
```

- [ ] **Step 6.4: Handle profile change to clear stale data**

When `SelectedProfile` changes, notify diagnostics views to clear

- [ ] **Step 6.5: Run tests**

Run: `dotnet test tests/AudiAI.Tests/AudiAI.Tests.csproj -c Release -v n`
Expected: 525+ PASS (new tests added)

- [ ] **Step 6.6: Commit**

```bash
git add src/AudiAI.App/ViewModels/MainViewModel.cs src/AudiAI.App/App.xaml.cs tests/AudiAI.Tests/ViewModelTests.cs
git commit -m "feat: wire vehicle selection into navigation and main view model"
```

---

### Task 7: Add Startup Regression Test (No Vehicle Presented as Connected)

**Files:**
- Modify: `tests/AudiAI.Tests/ViewModelTests.cs`

**Interfaces:**
- Verifies: MainViewModel at startup shows disconnected state

- [ ] **Step 7.1: Write test**

```csharp
[Fact]
public void MainViewModel_Startup_NoVehiclePresentedAsConnected()
{
    var interfaces = new InterfacesViewModel(new FakeDiscoveryService());
    var viewModel = CreateMain(interfaces);
    
    // Vehicle summary should not mention Audi A3
    Assert.DoesNotContain("Audi", viewModel.VehicleSummary);
    Assert.DoesNotContain("A3", viewModel.VehicleSummary);
    Assert.DoesNotContain("BGU", viewModel.VehicleSummary);
    
    // Should show "No vehicle selected" or equivalent
    Assert.Contains("No vehicle", viewModel.VehicleSummary, StringComparison.OrdinalIgnoreCase);
}
```

- [ ] **Step 7.2: Run test to verify it passes**

Run: `dotnet test tests/AudiAI.Tests/AudiAI.Tests.csproj -c Release --filter "FullyQualifiedName~MainViewModel_Startup_NoVehiclePresentedAsConnected" -v n`
Expected: PASS

- [ ] **Step 7.3: Commit**

```bash
git add tests/AudiAI.Tests/ViewModelTests.cs
git commit -m "test: regression test ensuring no vehicle presented as connected at startup"
```

---

### Task 8: Additional Regression Tests

**Files:**
- Modify: `tests/AudiAI.Tests/ViewModelTests.cs`

- [ ] **Step 8.1: Test automatic identification with unknown VIN**

```csharp
[Fact]
public async Task VehicleSelectionViewModel_AutomaticIdentification_UnknownVin_ShowsNoMatch()
{
    // Mock session returning unknown VIN
    // Verify IdentificationState == NoMatch
    // Verify appropriate message shown
}
```

- [ ] **Step 8.2: Test vehicle switching clears stale data**

```csharp
[Fact]
public void VehicleProfileRegistry_ProfileChange_ClearsStaleData()
{
    // Set profile A, then profile B
    // Verify dashboard/VehicleViewModel reflect new profile
    // Verify no cached data from profile A
}
```

- [ ] **Step 8.3: Test manual selection without adapter**

```csharp
[Fact]
public void VehicleSelectionViewModel_ManualSelection_WorksWithoutSession()
{
    // No session manager provided
    // CanIdentify == false
    // SelectProfileCommand still works
}
```

- [ ] **Step 8.4: Run all new tests**

Run: `dotnet test tests/AudiAI.Tests/AudiAI.Tests.csproj -c Release -v n`
Expected: All PASS

- [ ] **Step 8.5: Commit**

```bash
git add tests/AudiAI.Tests/ViewModelTests.cs
git commit -m "test: additional regression tests for vehicle selection workflows"
```

---

### Task 9: Update AGENTS.md

**Files:**
- Modify: `AGENTS.md`

- [ ] **Step 9.1: Update vehicle profile section**

Remove "Audi A3 8P/BGU är standardprofil i appen"
Add: "Appen startar utan vald fordonsprofil. Användaren identifierar fordonet automatiskt (via öppen session) eller väljer manuellt från katalogen. Audi A3 8P/BGU finns som test- och katalogprofil."

- [ ] **Step 9.2: Commit**

```bash
git add AGENTS.md
git commit -m "docs: update AGENTS.md for universal VAG platform (no default vehicle)"
```

---

### Task 10: Full Build and Test Suite

- [ ] **Step 10.1: Release build**

Run: `dotnet build AudiAIDiagnostic.sln -c Release --nologo`
Expected: 0 warnings, 0 errors

- [ ] **Step 10.2: Full test suite**

Run: `dotnet test tests/AudiAI.Tests/AudiAI.Tests.csproj -c Release --nologo`
Expected: All tests pass (523 + new tests)

- [ ] **Step 10.3: Localization parity check**

Run: PowerShell script to verify SV/EN key counts match

- [ ] **Step 10.4: Screenshot capture**

Run: `DIAGCORE_UI1_CAPTURE_DIR=... dotnet test ... --filter "FullyQualifiedName~ViewXamlTests"`

- [ ] **Step 10.5: Commit all remaining changes**

```bash
git add -A
git commit -m "chore: final build verification and test updates"
```

---

### Task 11: Implementation Report and Screenshots

- [ ] **Step 11.1: Write implementation report**

Document: changed files, test results, remaining limitations, screenshots

- [ ] **Step 11.2: Save to docs/product/ui-3-universal-vag-platform.md**

---

## Missing Diagnostic Capabilities (for Diagnostics Agent)

The automatic identification uses:
- `IDiagnosticSessionManager` — open session (existing)
- `UdsService` / `EcuIdentificationService` — read VIN via UDS 0x22 F190 (existing)
- `IOBDIIClient` — fallback read VIN via OBD-II Mode 09 PID 0x02 (existing)

No new communication capabilities needed. However, the diagnostics agent should note:
- VIN matching to engine code/platform is probabilistic (WMI+VDS only)
- No standard OBD-II PID for engine code or platform
- UDS 0x22 F1xx may contain more data but varies by ECU/brand
- Confirmation step is required by design