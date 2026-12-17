---
name: dotnet-wpf-engineer
description: Ändra Audi-appens C#/.NET, WPF/MVVM, DI, asynkrona livscykler, EF Core/SQLite, generell native interop, prestanda eller stabilitet.
---

# dotnet-wpf-engineer

1. Vid vyändringar, följ sidval, `DataTemplate`, ViewModel och DI. Kontrollera bindningar och kommandon med verkliga WPF-resurser på STA när ändringen påverkar rendering eller navigation.
2. Följ ägarskap och livslängd från DI till bakgrundsarbete. Håll blockerande I/O borta från UI-tråden, för cancellation till det lager som kan avbryta och avsluta polling vid navigering eller frånkoppling där rätt livscykel kräver det.
3. Vid lagringsändring, kontrollera migrering av befintlig SQLite-data, DbContext-livslängd och transaktionens gräns. Använd isolerad testdatabas.
4. Vid native-fel, kontrollera resursägarskap, arkitektur och undantagsvägar. Mät relevant svarstid eller resursförbrukning före prestandaspecifika ändringar. Använd [kodkartan](../../../AGENTS.md#kodkarta-och-standard).
