# Universal VAG Diagnostic Platform — Design Document

## Intent and Why

DiagCore AI currently starts with the Audi A3 8P/BGU profile hardcoded as the default vehicle. This makes the application feel Audi-specific rather than a universal VAG (Volkswagen Group) diagnostic platform covering Audi, Volkswagen, Seat, and Škoda.

The goal is to:
1. Start with **no vehicle selected** — a professional disconnected state
2. Provide **automatic vehicle identification** (read VIN from ECU, match to profile catalog)
3. Provide **manual vehicle selection** from a multi-brand catalog
4. Never silently fall back to Audi A3
5. Clearly separate real vehicle communication from simulation/catalog data

## Goals

- Application starts with `SelectedProfile = null` in `VehicleProfileRegistry`
- Dashboard shows "No vehicle identified" state with clear actions to identify or select
- Vehicle overview page shows "Select a vehicle" when no profile is active
- Automatic identification: read VIN via UDS/OBD-II → match to profile catalog → prompt confirmation
- Manual selection: searchable multi-brand catalog (Audi, Volkswagen, Seat, Škoda)
- All existing profiles (A3 8P, Golf 1K, A4 B6, Leon 1M, Octavia 1U) preserved as catalog entries
- Swedish and English localization preserved
- Both visual themes preserved
- No changes to diagnostic communication implementations

## Non-Goals

- Writing VIN back to ECU (immobilizer/security access not implemented)
- Full vehicle database with all VAG models (use existing 5 profiles as foundation)
- Automatic profile switching based on VIN without user confirmation
- Changes to diagnostic session management or transport layers

## Constraints

- .NET 10 / WPF / CommunityToolkit.Mvvm
- Existing DI pattern in `App.xaml.cs` must be followed
- `VehicleProfile` record in `AudiAI.Core.Models` unchanged
- `VehicleProfileRegistry` remains the single source of truth for profiles
- Tests must pass (523 currently)

## Approaches Considered

### Approach A: Minimal — Remove Default Only
Remove the hardcoded `SelectedProfile = Profiles[0]` in `CreateDefault()`. Update views to handle null profile gracefully.

**Trade-off:** Fastest, but no vehicle selection UI. User has no way to select a vehicle except through code/config.

### Approach B: Dashboard-Integrated Selector
Add a vehicle selector dropdown/button directly in the Dashboard and Vehicle views when no profile is selected.

**Trade-off:** Simple, but mixes selection workflow with diagnostic workspace. Doesn't scale well for multi-brand catalog.

### Approach C: Dedicated Vehicle Selection Page (Recommended)
Add a new page "Vehicle Selection" under the Overview group with two tabs:
- **Identify Automatically** — connects to open session, reads VIN, matches catalog, confirms
- **Select Manually** — searchable catalog by brand/model/year/engine

**Why this fits:**
- Separates selection workflow from diagnostic workspace
- Scales to more brands/profiles
- Clear UX: "Identify" vs "Select" are distinct actions
- Follows existing navigation pattern (new `NavigationEntry`)

## Design

### 1. VehicleProfileRegistry Changes
```csharp
// CreateDefault() - remove line 36: registry.SelectedProfile = registry.Profiles[0];
// SelectedProfile initialized to null (already default for nullable? No - it's non-nullable currently)
```
**Change:** Make `SelectedProfile` nullable (`VehicleProfile?`) and initialize to `null`.

### 2. DashboardViewModel Changes
- Accept `VehicleProfile?` (nullable)
- When null: show "No vehicle identified" hero with "Identify Vehicle" and "Select Vehicle" buttons
- When profile: show current vehicle info (existing behavior)
- `VehicleTitle`, `VehicleSubtitle`, `DrivetrainTitle` return localized "No vehicle selected" strings

### 3. VehicleViewModel Changes
- Handle null profile: show "Select a vehicle" state with catalog link
- When profile: show current behavior
- `Title`, `Subtitle`, `VinText`, `PlatformText` handle null gracefully

### 4. MainViewModel Changes
- `VehicleSummary` shows "No vehicle selected" when profile is null
- Listen to `VehicleProfileRegistry.PropertyChanged` for `SelectedProfile` changes
- Navigate to Vehicle Selection page when user clicks identify/select

### 5. New: VehicleSelectionViewModel + VehicleSelectionView.xaml
New page with two modes:
- **Automatic Identification**: 
  - Requires open session
  - Reads VIN via UDS 0x22 F190 or OBD-II Mode 09 PID 0x02
  - Matches VIN prefix (WMI + VDS) to catalog profiles
  - Shows match with confidence, user confirms
- **Manual Selection**:
  - Searchable/filterable list of all catalog profiles
  - Grouped by brand (Audi, Volkswagen, Seat, Škoda)
  - Shows manufacturer, model, year, engine, engine code, platform
  - Select → sets `VehicleProfileRegistry.SelectedProfile`

### 6. Localization Strings (add to both .resx)
| Key | SV | EN |
|-----|-----|-----|
| `VehicleSelection_Title` | Välj fordon | Select Vehicle |
| `VehicleSelection_IdentifyTab` | Identifiera automatiskt | Identify Automatically |
| `VehicleSelection_SelectTab` | Välj manuellt | Select Manually |
| `VehicleSelection_NoVehicle` | Inget fordon valt | No vehicle selected |
| `VehicleSelection_IdentifyAction` | Identifiera fordon | Identify Vehicle |
| `VehicleSelection_SelectAction` | Välj från katalog | Select from Catalog |
| `VehicleSelection_IdentifyRequiresSession` | Kräver öppen session | Requires open session |
| `VehicleSelection_ReadingVin` | Läser VIN från fordon... | Reading VIN from vehicle... |
| `VehicleSelection_VinRead` | VIN läst: {0} | VIN read: {0} |
| `VehicleSelection_MatchFound` | Match hittad: {0} {1} ({2}) | Match found: {0} {1} ({2}) |
| `VehicleSelection_NoMatch` | Ingen matchande profil för VIN {0} | No matching profile for VIN {0} |
| `VehicleSelection_ConfirmMatch` | Bekräfta och använd denna profil | Confirm and use this profile |
| `VehicleSelection_CatalogEmpty` | Inga profiler tillgängliga | No profiles available |
| `VehicleSelection_BrandAudi` | Audi | Audi |
| `VehicleSelection_BrandVolkswagen` | Volkswagen | Volkswagen |
| `VehicleSelection_BrandSeat` | Seat | Seat |
| `VehicleSelection_BrandSkoda` | Škoda | Skoda |
| `Dashboard_NoVehicleTitle` | Inget fordon identifierat | No vehicle identified |
| `Dashboard_NoVehicleMessage` | Identifiera fordonet automatiskt eller välj från katalogen. | Identify the vehicle automatically or select from the catalog. |
| `Dashboard_IdentifyVehicle` | Identifiera fordon | Identify Vehicle |
| `Dashboard_SelectVehicle` | Välj fordon | Select Vehicle |
| `Vehicle_NoVehicleTitle` | Inget fordon valt | No vehicle selected |
| `Vehicle_NoVehicleMessage` | Välj en fordonsprofil för att se specifikationer och sensordefinitioner. | Select a vehicle profile to view specifications and sensor definitions. |

### 7. Navigation
Add new `NavigationEntry`:
```csharp
new("vehicleselection", "Nav_VehicleSelection", "\uE804", vehicleSelection, overview)
```
Position after Dashboard, before Vehicle.

### 8. DI Registration (App.xaml.cs)
- Register `VehicleSelectionViewModel` as singleton
- Pass required services: `VehicleProfileRegistry`, `IDiagnosticSessionManager`, `LocalizationService`

### 9. Tests
- `VehicleProfileRegistry_CreateDefault_HasNoSelectedProfile` — registry starts with `SelectedProfile == null`
- `MainViewModel_Startup_NoVehiclePresentedAsConnected` — vehicle summary shows "No vehicle selected", not Audi A3
- `DashboardViewModel_NullProfile_ShowsDisconnectedState` — vehicle title shows localized "No vehicle identified"
- `VehicleViewModel_NullProfile_ShowsSelectPrompt` — shows "Select a vehicle" message
- `VehicleSelectionViewModel_AutomaticIdentification_RequiresSession` — identify action disabled without session
- `VehicleSelectionViewModel_ManualSelection_SetsProfile` — selecting a profile updates registry

## Files to Modify/Create

| File | Change |
|------|--------|
| `src/AudiAI.App/Services/VehicleProfileRegistry.cs` | `SelectedProfile` nullable, `CreateDefault()` no default selection |
| `src/AudiAI.App/ViewModels/DashboardViewModel.cs` | Handle null profile, disconnected state UI data |
| `src/AudiAI.App/ViewModels/VehicleViewModel.cs` | Handle null profile, select prompt |
| `src/AudiAI.App/ViewModels/MainViewModel.cs` | VehicleSummary for null, navigate to selection page |
| `src/AudiAI.App/ViewModels/VehicleSelectionViewModel.cs` | **New** — automatic ID + manual selection logic |
| `src/AudiAI.App/Views/VehicleSelectionView.xaml` | **New** — selection UI with two tabs |
| `src/AudiAI.App/Views/DashboardView.xaml` | Handle null profile in bindings, add action buttons |
| `src/AudiAI.App/Views/VehicleView.xaml` | Handle null profile, show select prompt |
| `src/AudiAI.App/Resources/Strings.resx` | Add SV localization keys |
| `src/AudiAI.App/Resources/Strings.en.resx` | Add EN localization keys |
| `src/AudiAI.App/App.xaml.cs` | Register VehicleSelectionViewModel, add NavigationEntry |
| `tests/AudiAI.Tests/ViewModelTests.cs` | Add regression tests for startup state |

## Diagnostic Engine Changes (Documentation Only)

No changes required to diagnostic communication implementations (`AudiAI.Communication.*`). The automatic identification uses existing services:
- `IDiagnosticSessionManager` — open session
- `UdsService` / `EcuIdentificationService` — read VIN via UDS 0x22 F190
- `IOBDIIClient` — fallback read VIN via OBD-II Mode 09 PID 0x02

These already exist and are registered in DI. The new `VehicleSelectionViewModel` will consume them.

## Review Focus

1. **Null profile at startup** — `VehicleProfileRegistry.CreateDefault()` must return registry with `SelectedProfile == null`; test verifies this
2. **Dashboard disconnected state** — when profile is null, dashboard shows "No vehicle identified" not "Audi A3 8P"; test verifies VehicleTitle
3. **Vehicle view empty state** — when profile is null, vehicle page shows "Select a vehicle" not Audi specs; test verifies Title
4. **No silent fallback** — nowhere in code should `SelectedProfile` be auto-set to Audi A3 without user action; grep for `AudiA3_8P_Bgu` usage
5. **Localization parity** — every new SV key has EN equivalent; test counts keys in both resx files