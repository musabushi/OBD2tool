<#
.SYNOPSIS
Samlar bevis från en HW-körning och skriver en sanerad godkannerapport.

.DESCRIPTION
Kopierar apploggar, VW D-PDU-logg, J2534-brygglogg och skärmbilder till
<DataDir>\evidence\, kontrollerar att local\ är Git-ignorerat och skriver
acceptance-report.md. Innehållet stannar lokalt: inga VIN, serienummer eller
rå CAN-trafik committas.

.PARAMETER TestId
Testidentitet, till exempel HW-01.

.PARAMETER DataDir
Den sessionskatalog som Start-DiagCoreApp använde (DIAGCORE_DATA_DIRECTORY).
Standard: senaste katalogen under local\.

.PARAMETER Description
Kort beskrivning av vad som utfördes.

.EXAMPLE
.\CollectEvidence.ps1 -TestId HW-01 -Description "TP2.0 omedelbar nedkoppling" -DataDir "C:\...\local\gateA-hw01-20261216-101500"
#>

[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$TestId,
    [Parameter(Mandatory = $true)][string]$Description,
    [string]$DataDir,
    [string]$VehicleInfo = 'Audi A3 8P 2007 1.6 BSE',
    [string]$Adapter = 'VAS 6154A USB',
    [string]$Transport = 'VW D-PDU OS 34.0.0'
)

$ErrorActionPreference = 'Stop'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$localRoot = Join-Path $repoRoot 'local'

if ([string]::IsNullOrWhiteSpace($DataDir)) {
    $latest = Get-ChildItem -Path $localRoot -Directory -ErrorAction SilentlyContinue |
        Sort-Object LastWriteTime -Descending |
        Select-Object -First 1
    if ($null -eq $latest) {
        throw "Ingen sessionskatalog hittades under $localRoot. Ange -DataDir."
    }

    $DataDir = $latest.FullName
}

if (-not (Test-Path $DataDir)) {
    throw "Sessionskatalogen finns inte: $DataDir"
}

$evidenceDir = Join-Path $DataDir 'evidence'
$screenshotDir = Join-Path $DataDir 'screenshots'
New-Item -ItemType Directory -Force -Path $evidenceDir | Out-Null

$vendorLogSource = 'C:\ProgramData\Volkswagen\VW_D_PDU_API_OS\logs'
$fallbackAppLogs = Join-Path $env:LOCALAPPDATA 'AudiAIDiagnostic\logs'

$copied = New-Object System.Collections.Generic.List[string]

function Copy-LogsInto {
    param(
        [string]$Source,
        [string]$Filter,
        [string]$Prefix,
        [string]$Destination
    )

    if (-not (Test-Path $Source)) {
        Write-Host "  hoppar over (saknas): $Source" -ForegroundColor DarkGray
        return
    }

    $files = Get-ChildItem -Path $Source -Filter $Filter -File -ErrorAction SilentlyContinue
    if (-not $files) {
        Write-Host "  inga filer matchade $Filter i $Source" -ForegroundColor DarkGray
        return
    }

    foreach ($file in $files) {
        $target = Join-Path $Destination ($Prefix + '_' + $file.Name)
        Copy-Item -LiteralPath $file.FullName -Destination $target -Force
        $copied.Add($target)
        Write-Host "  kopierade $($file.Name)" -ForegroundColor Green
    }
}

Write-Host '=== DiagCore evidensinsamling ===' -ForegroundColor Cyan
Write-Host "Test:      $TestId"
Write-Host "Beskrivning: $Description"
Write-Host "Session:   $DataDir"
Write-Host "Bevis:     $evidenceDir"
Write-Host ''

Write-Host '[1/5] Apploggar (DIAGCORE_DATA_DIRECTORY\logs)' -ForegroundColor Yellow
Copy-LogsInto -Source (Join-Path $DataDir 'logs') -Filter '*.log' -Prefix 'app' -Destination $evidenceDir
if ($copied.Count -eq 0) {
    Write-Host '  provar ordinarie profil' -ForegroundColor DarkGray
    Copy-LogsInto -Source $fallbackAppLogs -Filter '*.log' -Prefix 'app' -Destination $evidenceDir
}

Write-Host '[2/5] VW D-PDU API-loggar' -ForegroundColor Yellow
Copy-LogsInto -Source $vendorLogSource -Filter 'PDUAPI_VW_*.log' -Prefix 'vendor' -Destination $evidenceDir

Write-Host '[3/5] J2534-bryggloggar' -ForegroundColor Yellow
Copy-LogsInto -Source $DataDir -Filter 'bridge*.log' -Prefix 'bridge' -Destination $evidenceDir
Copy-LogsInto -Source (Join-Path $DataDir 'logs') -Filter 'bridge*.log' -Prefix 'bridge' -Destination $evidenceDir

Write-Host '[4/5] Skarmbilder' -ForegroundColor Yellow
if (Test-Path $screenshotDir) {
    foreach ($png in Get-ChildItem -Path $screenshotDir -Filter '*.png' -File -ErrorAction SilentlyContinue) {
        $target = Join-Path $evidenceDir $png.Name
        Copy-Item -LiteralPath $png.FullName -Destination $target -Force
        $copied.Add($target)
        Write-Host "  kopierade $($png.Name)" -ForegroundColor Green
    }
}

Write-Host '[5/5] Git-undantag och saneringskontroll' -ForegroundColor Yellow
$ignoreOutput = & git -C $repoRoot check-ignore -v 'local/probe.log' 2>$null
$ignoreOk = $LASTEXITCODE -eq 0
if ($ignoreOk) {
    Write-Host "  local/ ar Git-ignorerat: $ignoreOutput" -ForegroundColor Green
}
else {
    Write-Host '  VARNING: local/ ar INTE Git-ignorerat. Committa inte bevisen.' -ForegroundColor Red
}

$vinPattern = '\b[A-HJ-NPR-Z0-9]{17}\b'
$vinHits = @()
foreach ($file in $copied) {
    $text = Get-Content -LiteralPath $file -Raw -ErrorAction SilentlyContinue
    if ($null -eq $text) { continue }
    if ($text -match $vinPattern) {
        $vinHits += (Split-Path $file -Leaf)
    }
}

if ($vinHits.Count -gt 0) {
    Write-Host ('  VARNING: VIN-liknande strang i: ' + ($vinHits -join ', ')) -ForegroundColor Red
    Write-Host '  Lagra aldrig dessa filer i Git. Rapporten nedan innehaller dem inte.' -ForegroundColor Red
}
else {
    Write-Host '  inga VIN-liknande strangar i kopierade filer' -ForegroundColor Green
}

$commit = (& git -C $repoRoot log -1 --format='%H %s' 2>$null) -join ' '
if ([string]::IsNullOrWhiteSpace($commit)) { $commit = 'okant' }

$appExe = Join-Path $repoRoot 'src\AudiAI.App\bin\Release\net10.0-windows10.0.19041.0\AudiAI.App.exe'
$appStamp = if (Test-Path $appExe) { (Get-Item $appExe).LastWriteTime.ToString('yyyy-MM-dd HH:mm:ss') } else { 'saknas' }
$hostExe = Join-Path $repoRoot 'artifacts\j2534host\AudiAI.J2534Host.exe'
$hostStamp = if (Test-Path $hostExe) { (Get-Item $hostExe).LastWriteTime.ToString('yyyy-MM-dd HH:mm:ss') } else { 'saknas' }

$reportPath = Join-Path $evidenceDir 'acceptance-report.md'

$header = @"
# DiagCore AI - godkannerapport for hårdvarutest

| Falt | Varde |
|------|-------|
| Test | $TestId |
| Beskrivning | $Description |
| Datum | $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss') |
| Fordon | $VehicleInfo |
| Adapter | $Adapter |
| Transport | $Transport |
| Sessionskatalog | ``$DataDir`` |
| Git HEAD | $commit |
| App-build | $appStamp |
| J2534-vard | $hostStamp |
| OS | $([System.Runtime.InteropServices.RuntimeInformation]::OSDescription) |
| .NET | $([System.Runtime.InteropServices.RuntimeInformation]::FrameworkDescription) |

## Miljokontroll

| Kontroll | Resultat |
|----------|----------|
| local/ Git-ignorerat | $(if ($ignoreOk) { 'JA' } else { 'NEJ - atgarda' }) |
| VIN-liknande strangar i kopior | $(if ($vinHits.Count -gt 0) { 'JA - ' + ($vinHits -join ', ') } else { 'inga' }) |
| App exe finns | $(if (Test-Path $appExe) { 'ja' } else { 'nej' }) |
| J2534-vard finns | $(if (Test-Path $hostExe) { 'ja' } else { 'nej' }) |

## Godkannandekriterier (fyll i efter granskning)

| Kriterium | Status | Notering |
|-----------|--------|----------|
| Korrekt ECU-identifikation | | |
| Inga ovantade 0x11-fel | | |
| Stabilt modulhandtag | | |
| KLL: COMM_STARTED -> ONLINE -> OFFLINE | | |
| STOPCOMM slutstatus dokumenterad | | |
| Alla native-anrop returnerar 0 | | |
| Ingen extra diagnostiktrafik | | |
| Rätt protokollvag (ingen tyst fallback) | | |

## Native-returkoder (fran apploggen)

Fyll i fran loggen; jamfor med PduConstants.

| Steg | Forvantat | Faktiskt |
|------|-----------|----------|
| PDUConstruct | 0x00000000 | |
| PDUModuleConnect | 0x00000000 | |
| PDUCreateComLogicalLink | 0x00000000 | |
| PDUConnect | 0x00000000 | |
| STARTCOMM -> COMM_STARTED | 0x8052 | |
| SENDRECV 1A 9B -> 5A 9B | 0x8012 | |
| STOPCOMM | 0x00000000 | |
| PDUDisconnect | 0x00000000 | |
| PDUDestroyComLogicalLink | 0x00000000 | |
| PDUModuleDisconnect | 0x00000000 | |
| PDUDestruct | 0x00000000 | |

## Handtag

| Handtag | Varde |
|---------|-------|
| hMod | |
| hCll | |

## Tidslinje (fran vendorloggen)

| Tid | Handelse |
|-----|----------|
| | modul ansluten |
| | CLL skapad |
| | CLL ansluten |
| | STARTCOMM -> COMM_STARTED |
| | SENDRECV -> 5A 9B |
| | STOPCOMM |
| | frankoppling -> OFFLINE |
| | modul frankopplad |

## Bevisfiler

"@

Set-Content -LiteralPath $reportPath -Value $header -Encoding utf8

foreach ($file in Get-ChildItem -Path $evidenceDir -File | Sort-Object Name) {
    if ($file.FullName -eq $reportPath) { continue }
    $kb = [math]::Round($file.Length / 1KB, 1)
    Add-Content -LiteralPath $reportPath -Value "- ``$($file.Name)`` ($kb KB)"
}

$footer = @"

## Bedomning

**PASS / FAIL / DELVIS** - fyll i efter granskning.

## Sanering

- Rapporten innehaller inga VIN, serienummer eller rad CAN-trafik.
- Raloggar ligger kvar i denna katalog och ar Git-ignorerade via ``local/``.
- Committa aldrig katalogen ``local/``.

---
*Genererad av CollectEvidence.ps1 $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')*
"@

Add-Content -LiteralPath $reportPath -Value $footer

Write-Host ''
Write-Host '=== Klart ===' -ForegroundColor Cyan
Write-Host "Rapport: $reportPath"
Write-Host "Filer:   $($copied.Count) kopierade"
