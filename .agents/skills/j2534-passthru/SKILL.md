---
name: j2534-passthru
description: Granska SAE J2534, MongoosePro JLR, PassThru API, flow-control-filter, skillnaden mellan CAN och ISO15765 samt native DLL eller x86/x64-värd.
---

# j2534-passthru

1. Börja i appens värdlocator och `AudiAI.J2534Host/Program.cs`. Följ vald DLL till `J2534NativeApi`. Granska registervy, PE-arkitektur och faktiskt paketerad värd separat.
2. Fastställ kanalprotokollet före granskning av `PASSTHRU_MSG`. Använd leverantörens deklarationer för struct-layout och det valda protokollets kontrakt för PCI, CAN-ID och nyttolast.
3. Följ filterinstallation, kanalägarskap och upplåsning även vid fel efter `PassThruConnect`. Kontrollera returstatus, antal meddelanden och total timeout. Testa via rätt värd med lämplig testdubbel.
4. Skilj DLL-laddning, `PassThruOpen`, kanalöppning och giltigt ECU-svar i rapporteringen. Se [J2534-referensen](../../../docs/knowledge-base/j2534-reference.md).
