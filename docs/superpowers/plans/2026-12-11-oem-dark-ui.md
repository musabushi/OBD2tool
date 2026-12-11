# Professional OEM Dark UI – Implementation Plan

## Current State Analysis

**Existing:**
- WPF project: `AudiAI.App` (net10.0-windows10.0.19041.0)
- Single theme file: `Resources/Theme.Dark.xaml` with palette, cards, navigation, buttons, DataGrid
- MainWindow: 248px sidebar (ListBox), top status bar, ContentControl for pages
- 10 pages via `NavigationEntry`: Dashboard, Vehicle, Interfaces, Diagnostics, AI, History, Settings, OBD-II, LiveData, VAG-katalog
- MVVM with CommunityToolkit.Mvvm, DI in `App.xaml.cs`
- All diagnostic logic in separate projects (Communication, Vehicle, AI, Storage) — **must not touch**

**Target Design (from spec):**
- Palette: Background #0B1120, Sidebar #101827, Surface #172235, Elevated #1D2B40, Border #29384D, Primary #3B82F6, Success #22C55E, Warning #F59E0B, Danger #EF4444, AI #14B8A6
- Layout: 240px collapsible sidebar, 64px top bar, main content area
- 12 pages: Dashboard, Vehicle Overview, Auto Scan, Control Units, Fault Codes, Live Data, ECU Coding, Adaptations, AI Mechanic, Reports, Hardware Manager, Settings
- Components: DiagnosticCardStyle, NavigationButtonStyle, StatusCard, NavigationItem, ConnectionIndicator
- Real MVVM navigation, loading/empty/error states, responsive, accessible

## Implementation Strategy

**Approach:** Incremental migration — new theme system alongside old, then swap views one by one. Preserve all existing ViewModels and diagnostic logic. Zero changes to Communication/Vehicle/AI/Storage projects.

## Task Breakdown

### Task 1: Theme System Foundation
**Files to create:**
- `src/AudiAI.App/Themes/Colors.xaml` — design tokens (Color + SolidColorBrush)
- `src/AudiAI.App/Themes/Typography.xaml` — font sizes, weights, TextBlock styles
- `src/AudiAI.App/Themes/Buttons.xaml` — button styles (Primary, Secondary, Ghost, Danger, Icon)
- `src/AudiAI.App/Themes/Cards.xaml` — DiagnosticCardStyle, StatusCard, ElevatedCard
- `src/AudiAI.App/Themes/Controls.xaml` — NavigationButtonStyle, NavigationItem, ConnectionIndicator, StatusBadge, Input styles

**Files to modify:**
- `src/AudiAI.App/App.xaml` — merge new dictionaries, keep DataTemplates

**Tests:** Build 0 warnings; visual smoke test via ViewXamlTests

### Task 2: MainWindow & Navigation Shell
**Files to modify:**
- `src/AudiAI.App/MainWindow.xaml` — new layout (240px sidebar, 64px top bar, ContentControl)
- `src/AudiAI.App/MainWindow.xaml.cs` — minimal (InitializeComponent only)

**Files to update:**
- `src/AudiAI.App/ViewModels/MainViewModel.cs` — update Pages collection to 12 pages with new keys/titles/glyphs; keep all existing ViewModel dependencies; add `IsSidebarCollapsed` property

**Mapping old → new pages:**
| Old Key | New Key | New Title | Notes |
|---------|---------|-----------|-------|
| dashboard | dashboard | Dashboard | Same VM |
| vehicle | vehicle | Vehicle Overview | Same VM |
| interfaces | hardware | Hardware Manager | Rename InterfacesViewModel → HardwareViewModel (or keep) |
| diagnostics | faultcodes | Fault Codes | DiagnosticsViewModel → FaultCodesViewModel |
| ai | aidebug | AI Mechanic | Same VM |
| history | reports | Reports | HistoryViewModel → ReportsViewModel |
| settings | settings | Settings | Same VM |
| obdii | autoscn | Auto Scan | ObdIIViewModel → AutoScanViewModel |
| livedata | livedata | Live Data | Same VM |
| vag | controlunits | Control Units | VagCatalogViewModel → ControlUnitsViewModel |
| — | adaptations | Adaptations | New VM (placeholder) |
| — | ecucoding | ECU Coding | New VM (placeholder) |

**Tests:** All existing ViewModelTests pass; new navigation works

### Task 3: Core Views Migration (Dashboard, Vehicle, Live Data, AI Mechanic)
**Files to modify:** Update each view to use new theme styles (DiagnosticCardStyle, StatusCard, etc.)
- `src/AudiAI.App/Views/DashboardView.xaml`
- `src/AudiAI.App/Views/VehicleView.xaml`
- `src/AudiAI.App/Views/LiveDataView.xaml`
- `src/AudiAI.App/Views/AiMechanicView.xaml`

**New components used:** StatusCard for battery/connection, DiagnosticCardStyle for content cards

**Tests:** ViewXamlTests pass; visual consistency

### Task 4: Diagnostic/Interface Views Migration (Auto Scan, Fault Codes, Control Units)
**Files to create:**
- `src/AudiAI.App/Views/AutoScanView.xaml` (+ .xaml.cs)
- `src/AudiAI.App/Views/FaultCodesView.xaml` — migrate from DiagnosticsView
- `src/AudiAI.App/Views/ControlUnitsView.xaml` — migrate from VagCatalogView

**Files to modify:**
- `src/AudiAI.App/ViewModels/ObdIIViewModel.cs` → `AutoScanViewModel.cs` (rename/refactor)
- `src/AudiAI.App/ViewModels/DiagnosticsViewModel.cs` → `FaultCodesViewModel.cs`
- `src/AudiAI.App/ViewModels/VagCatalogViewModel.cs` → `ControlUnitsViewModel.cs`

**Tests:** All view model tests pass; XAML loads

### Task 5: Placeholder Views for New Pages (ECU Coding, Adaptations, Reports, Hardware Manager)
**Files to create:**
- `src/AudiAI.App/ViewModels/ReportsViewModel.cs` (from HistoryViewModel)
- `src/AudiAI.App/ViewModels/ECUCodingViewModel.cs` (placeholder, reads safety settings)
- `src/AudiAI.App/ViewModels/AdaptationsViewModel.cs` (placeholder)
- `src/AudiAI.App/ViewModels/HardwareViewModel.cs` (from InterfacesViewModel)

**Files to create:**
- `src/AudiAI.App/Views/ReportsView.xaml`
- `src/AudiAI.App/Views/ECUCodingView.xaml`
- `src/AudiAI.App/Views/AdaptationsView.xaml`
- `src/AudiAI.App/Views/HardwareView.xaml`

**Tests:** All load without XAML errors

### Task 6: Cleanup & Verification
**Files to delete:** `Resources/Theme.Dark.xaml` (after full migration)
**Files to update:** `App.xaml` (remove old theme reference)
**Run:** Full build, full test suite, app launch, log check

## Risk Mitigation

| Risk | Mitigation |
|------|------------|
| Breaking existing diagnostic flows | Zero changes to ViewModel logic; only XAML/style updates |
| Theme conflicts | New theme uses distinct keys; old theme removed only after all views migrated |
| Navigation regression | Keep `NavigationEntry` structure; only change keys/titles |
| Test breakage | Update ViewModelTests constructor signatures incrementally |

## Execution Order

1. Task 1 (Theme) → 2 (Shell) → 3 (Core views) → 4 (Diagnostic views) → 5 (Placeholders) → 6 (Cleanup)

Each task: write failing test where applicable → implement → verify → commit.

**Ready to start Task 1?** Reply "start" to begin implementation.