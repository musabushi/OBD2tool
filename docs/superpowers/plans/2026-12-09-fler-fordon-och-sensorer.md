# Fler fordon och sensorer — implementationsplan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Lägg till ytterligare VAG-fordonprofiler och generiska VAG-sensorer så att appen täcker fler än bara A3 8P 1.6 MPI BGU, utan att behöva en bil för att verifiera.

**Architecture:** Nya statiska fordonprofile-fabriker (samma mönster som `AudiA3_8P_Bgu`) i `AudiAI.Vehicle`, som returnerar `VehicleProfile` med delade generiska sensorer från `ObdSensorCatalogue`. App-lagret registrerar flera profiler i DI och låter användaren välja vilken som är aktiv (eller så visas alla i en lista). Sensorer som är gemensamma för VAG-motorer läggs till i `ObdSensorCatalogue`.

**Tech Stack:** .NET 10, C#, xUnit, `AudiAI.Core.Models.VehicleProfile`, `AudiAI.Vehicle.ObdSensorCatalogue`.

**Spec:** Inget separat designdokument; beslut fattas i planen (se nedan).

## Global Constraints

- Skrivskyddat: ingen kodning, adaptation, aktivering, säkerhetsåtkomst.
- Inga påhittade värden eller anslutningar; ingen hårdvarukontakt.
- `AudiAI.Core` har inga projekt-/paketreferenser.
- `TreatWarningsAsErrors=true`; bygget ska ge 0 varningar.
- Svenska UI-strängar.
- Alla tester ska kunna köras utan bil, VCDS eller DLL.

## Review Focus

- Nya fordonprofiler måste ha unika nycklar och rimliga värden (tillverkningsår, motor, bränsle, växellåda).
- Sensorer i `ObdSensorCatalogue` får inte duplicera befintliga nycklar (t.ex. `engine.rpm` finns redan).
- Varje ny profil måste ha minst en sensordefinition.
- DI-registreringar i `App.xaml.cs` måste matcha konstruktorerna i view-modellerna som tar `VehicleProfile`.

## Filkarta

**Skapas**
- `src/AudiAI.Vehicle/VwGolf1K_Apf.cs` — VW Golf 1K 1.6 MPI APF-profil
- `src/AudiAI.Vehicle/AudiA4B6_Avl.cs` — Audi A4 B6 2.4 V6 AVL-profil
- `src/AudiAI.Vehicle/SeatLeon1M_Ayz.cs` — Seat Leon 1M 1.8T 20V AQA-profil
- `src/AudiAI.Vehicle/SkodaOctavia1U_Aee.cs` — Skoda Octavia 1U 1.8T AEH-profil
- `tests/AudiAI.Tests/Vehicle/VwGolf1K_ApfTests.cs`
- `tests/AudiAI.Tests/Vehicle/AudiA4B6_AvlTests.cs`
- `tests/AudiAI.Tests/Vehicle/SeatLeon1M_AyzTests.cs`
- `tests/AudiAI.Tests/Vehicle/SkodaOctavia1U_AeeTests.cs`

**Ändras**
- `src/AudiAI.Vehicle/ObdSensorCatalogue.cs` — fler generiska VAG-sensorer (t.ex. PID 0x00 stödda PIDs, PID 0x03 bränslesystemstatus, PID 0x07 körtemperatur, PID 0x1C OBD-krav)
- `src/AudiAI.App/App.xaml.cs` — registrera flera fordonprofiler i DI
- `src/AudiAI.App/ViewModels/VehicleViewModel.cs` — stöd för att byta vald profil (eller lista alla)
- `src/AudiAI.App/ViewModels/MainViewModel.cs` — eventuell ny sida eller väljare
- `tests/AudiAI.Tests/ViewModelTests.cs` — uppdatera om konstruktorn ändras

---

### Task 1: Fler sensorer i ObdSensorCatalogue

**Files:**
- Modify: `src/AudiAI.Vehicle/ObdSensorCatalogue.cs`
- Test: `tests/AudiAI.Tests/Vehicle/ObdSensorCatalogueTests.cs` (ny)

**Interfaces:**
- Consumes: `SensorDefinition` (Key, DisplayName, Unit, Source, ObdPid, Scale, Offset, Minimum, Maximum)
- Produces: nya `SensorDefinition`-poster i `Create()`

- [ ] **Step 1: Skriv test för nya sensorer**

```csharp
[Fact]
public void Create_IncludesGenericVagSensors()
{
    var sensors = ObdSensorCatalogue.Create();

    Assert.Contains(sensors, s => s.Key == "fuel.system.status.bank1");
    Assert.Contains(sensors, s => s.Key == "engine.temp");
    Assert.Contains(sensors, s => s.Key == "obd.requirements");
    Assert.All(sensors, s => Assert.NotNull(s.Key));
    Assert.All(sensors, s => Assert.NotNull(s.DisplayName));
}
```

- [ ] **Step 2: Kör testet och se det faila** — testet ska kompilera men misslyckas eftersom sensorerna inte finns ännu.

- [ ] **Step 3: Implementera nya sensorer**

Lägg till i `ObdSensorCatalogue.Create()`:
- `fuel.system.status.bank1` — PID 0x03, bränslesystemstatus
- `engine.temp` — PID 0x05 (kan finnas som coolant temp redan; använd annat namn om det kolliderar)
- `obd.requirements` — PID 0x1C, OBD-krav

Kolla befintliga nycklar för att undvika dubbletter.

- [ ] **Step 4: Kör testet** — ska passa.

- [ ] **Step 5: Commit**

```bash
git add src/AudiAI.Vehicle/ObdSensorCatalogue.cs tests/AudiAI.Tests/Vehicle/ObdSensorCatalogueTests.cs
git commit -m "feat: fler generiska VAG-sensorer i ObdSensorCatalogue"
```

---

### Task 2: Fler fordonprofiler

**Files:**
- Create: `src/AudiAI.Vehicle/VwGolf1K_Apf.cs`, `src/AudiAI.Vehicle/AudiA4B6_Avl.cs`, `src/AudiAI.Vehicle/SeatLeon1M_Ayz.cs`, `src/AudiAI.Vehicle/SkodaOctavia1U_Aee.cs`
- Test: motsvarande testfiler för varje profil

**Interfaces:**
- Consumes: `ObdSensorCatalogue.Create()` (delade sensorer)
- Produces: `VehicleProfile.Create()` statiska fabriker för varje profil

- [ ] **Step 1: Skriv tester för varje profil**

Varje test verifierar tillverkare, modell, år, motor, motor kod, bränsle, växellåda och att minst en sensor finns.

- [ ] **Step 2: Kör testen och se dem faila** — `CS0246` (klassen finns inte).

- [ ] **Step 3: Implementera profiler**

Följ mönstret från `AudiA3_8P_Bgu.cs`:

```csharp
public static class VwGolf1K_Apf
{
    public const string ProfileKey = "vw-golf-1k-2003-apf";

    public static VehicleProfile Create() => new()
    {
        Manufacturer = "Volkswagen",
        Model = "Golf 1K",
        ModelYear = 2003,
        Engine = "1.6 MPI",
        EngineCode = "APF",
        FuelType = "Bensin",
        Transmission = "Manuell",
        Sensors = ObdSensorCatalogue.Create()
    };
}
```

- [ ] **Step 4: Kör testen** — ska passa.

- [ ] **Step 5: Commit**

```bash
git add src/AudiAI.Vehicle/VwGolf1K_Apf.cs src/AudiAI.Vehicle/AudiA4B6_Avl.cs src/AudiAI.Vehicle/SeatLeon1M_Ayz.cs src/AudiAI.Vehicle/SkodaOctavia1U_Aee.cs tests/AudiAI.Tests/Vehicle/*.cs
git commit -m "feat: fyra nya VAG-fordonprofiler"
```

---

### Task 3: Registrera flera profiler i DI och låt användaren välja

**Files:**
- Modify: `src/AudiAI.App/App.xaml.cs`
- Modify: `src/AudiAI.App/ViewModels/VehicleViewModel.cs` (om det behövs för att byta profil)
- Modify: `src/AudiAI.App/ViewModels/MainViewModel.cs` (om ny sida läggs till)
- Test: `tests/AudiAI.Tests/ViewModelTests.cs`

**Interfaces:**
- Consumes: de nya profilklasserna
- Produces: DI-registreringar, eventuell ny navigation

- [ ] **Step 1: Skriv test för DI-registrering**

Verifiera att `ConfigureServices` kan skapas med flera profiler, eller att en vald profil kan användas.

- [ ] **Step 2: Kör testet och se det faila**

- [ ] **Step 3: Implementera DI-registrering**

Registrera alla profiler som singleton med nyckel, eller lägg till en `SelectedVehicleProfile` i `VehicleViewModel` / `MainViewModel`.

- [ ] **Step 4: Kör testen och hela ViewModelTests** — ska passa.

- [ ] **Step 5: Commit**

```bash
git add src/AudiAI.App/App.xaml.cs src/AudiAI.App/ViewModels/VehicleViewModel.cs src/AudiAI.App/ViewModels/MainViewModel.cs tests/AudiAI.Tests/ViewModelTests.cs
git commit -m "feat: flera VAG-fordonprofiler registrerade i DI"
```

---

### Task 4: Full build och test

**Files:** Inga nya.

- [ ] **Step 1: Bygg hela lösningen**

Run: `dotnet build AudiAIDiagnostic.sln -c Release --nologo`
Expected: 0 varningar, 0 fel.

- [ ] **Step 2: Kör alla tester**

Run: `dotnet test AudiAIDiagnostic.sln -c Release --nologo --no-build`
Expected: alla gröna.

- [ ] **Step 3: Commit**

```bash
git commit -m "test: alla tester gröna efter nya fordonprofiler"
```