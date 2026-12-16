# OBD-II

**Dokumenterad.** SAE J1979 definierar emissionsrelaterade diagnostiktjänster. Utgå från rätt revision för aktuell profil. Projektet har kod för Mode 01 (värden och PID-stöd), 02 (Freeze Frame), 03/07 (bekräftade och väntande DTC) samt 09 (fordonsinformation). [SAE J1979](https://saemobilus.sae.org/standards/j1979_200204-e-e-diagnostic-test-modes-equivalent-iso-dis-15031-5april-30-2002)

- Mode 01 PID `01` avser monitorstatus, MIL och DTC-antal. Validera läsningens svarskälla, PID och datalängd innan bitfält tolkas.
- Mode 02 adresserar en PID och en bildruta. PID `02` i Mode 02 identifierar utlösande DTC. Bildrutenumret är separat från positionen i en DTC-lista. [J1979, Service 02](https://www.pgmfi.org/files/sae_j1979_207.pdf#page=69)
- Bevara enhet, skalning och datans giltighet för varje PID. Ett fordon kan sakna stöd för en i standarden definierad PID.

**Verifierad i kod.** `LiveDataService`, `ReadinessService` och `FreezeFrameService` ligger under `Communication/ObdII`. `ObdIIProtocol` och `ObdPidDecode` ligger under `Core/ObdII`. VAS D-PDU begränsar den egna OBD-vägen till Mode 01, 02 och 09. Freeze Frame har en känd formatavvikelse. [OBD-tjänster](../../src/AudiAI.Communication/ObdII/) · [D-PDU-session](../../src/AudiAI.Communication/Sessions/Vas6154PduSession.cs) · [Kända problem](known-issues.md)

**Obekräftad.** Fordonsstöd per PID, variant och transport kräver verifierad läsning med den aktuella kombinationen.
