# HW-07 · Gate C · Motorvarvtal (Mode 01 PID 0x0C)
#
# Normal appkörning. Anslut VAS 6154-raden, öppna OBD-II och tryck
# "Motorvarvtal" en gång. En förfrågan, ingen pollning.
#
# Förutsättningar:
#   HW-04 godkänt och PID 0x0C annonserad i PID 0x00-mappen.
#   MOTORN SKA GÅ på tomgång.
#
# Godkännandekriterier:
#   Varvtal > 0 och rimligt för tomgång (typiskt 700-900 rpm).
#   Jämför gärna värdet mot instrumentets varvräknare.

. (Join-Path $PSScriptRoot '_common.ps1')

$data = New-DiagCoreSessionDirectory -Gate 'gateC' -TestId 'hw07'

Write-Host '=== HW-07 · Motorvarvtal (PID 0x0C) ===' -ForegroundColor Cyan
Write-Host 'MOTORN SKA GÅ på tomgång.' -ForegroundColor Red
Write-Host 'Anslut VAS 6154-raden, öppna OBD-II och tryck "Motorvarvtal" en gång.' -ForegroundColor Yellow

Start-DiagCoreApp -DataDirectory $data -ApplicationArguments @("--qualify-obd2-vas", "--qualify-scenario", "HW07")

Write-EvidenceHint -TestId 'HW-07' -DataDirectory $data `
    -Description 'Enskild läsning av motorvarvtal (Mode 01 PID 0x0C) med motorn i gång'
