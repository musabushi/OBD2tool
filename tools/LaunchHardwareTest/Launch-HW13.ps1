# HW-13 · Gate E · Konnwei: endast modell och Windows-transport
#
# Gate E identifierar adaptern. Den kör INGEN diagnostik mot fordonet och
# ingen ELM327-session finns implementerad (avsiktligt blockerad).
#
# Steg:
#   1. Läs av adapterns etikett och Bluetooth-namn.
#   2. Kontrollera vilken Windows-transport som faktiskt används:
#      Bluetooth Classic SPP (COM-port), BLE (GATT) eller Wi-Fi (TCP 35000).
#      Anta inte SPP, BLE eller Wi-Fi utan att verifiera det.
#   3. Kör appen och kontrollera att adaptern listas av ELM327-detekteringen
#      (DiagnosticInterfaceDescriptor.HasUnambiguousElm327Serial/Bluetooth/Ble).
#   4. Dokumentera modell, firmware (om det går att läsa utan diagnostik) och transport.
#
# Godkännandekriterier:
#   Modell och transport är dokumenterade och entydiga. Ingen OBD-förfrågan skickas.
#
# STOPPREGEL: om adaptern inte kan identifieras entydigt stannar Gate E som BLOCKERAD.

. (Join-Path $PSScriptRoot '_common.ps1')

$data = New-DiagCoreSessionDirectory -Gate 'gateE' -TestId 'hw13'

Write-Host '=== HW-13 · Konnwei modell + Windows-transport (ingen diagnostik) ===' -ForegroundColor Cyan
Write-Host 'Adaptern behöver INTE vara ansluten till bilen.' -ForegroundColor Yellow
Write-Host 'Dokumentera etikett, Bluetooth-namn och faktisk Windows-transport.' -ForegroundColor Yellow

Start-DiagCoreApp -DataDirectory $data

Write-EvidenceHint -TestId 'HW-13' -DataDirectory $data `
    -Adapter 'Konnwei (modell ej fastställd)' -Transport 'Windows-transport att fastställa' `
    -Description 'Konnwei modell- och transportidentifiering utan diagnostik mot fordonet'
