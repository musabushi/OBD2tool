# Gemensamma hjälpfunktioner för HW-kampanjens startskript.
# Dot-sourcas av Launch-HW*.ps1. Skapar aldrig en fordonsanslutning själv.

$ErrorActionPreference = 'Stop'

function Get-DiagCoreRepoRoot {
    # tools\LaunchHardwareTest\_common.ps1 -> repo root
    return (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
}

function Get-DiagCoreAppExe {
    return Join-Path (Get-DiagCoreRepoRoot) 'src\AudiAI.App\bin\Release\net10.0-windows10.0.19041.0\AudiAI.App.exe'
}

function Assert-DiagCoreBuild {
    $exe = Get-DiagCoreAppExe
    if (-not (Test-Path $exe)) {
        throw "Appen saknas: $exe`nKör: dotnet build AudiAIDiagnostic.sln -c Release"
    }

    return $exe
}

function Assert-DiagCoreJ2534Host {
    $hostExe = Join-Path (Get-DiagCoreRepoRoot) 'artifacts\j2534host\AudiAI.J2534Host.exe'
    if (-not (Test-Path $hostExe)) {
        throw "Publicerad x86 J2534-värd saknas: $hostExe`nKör: dotnet publish src\AudiAI.J2534Host -c Release -r win-x86 --self-contained -p:PublishSingleFile=true -o artifacts\j2534host"
    }

    return $hostExe
}

function New-DiagCoreSessionDirectory {
    param(
        [Parameter(Mandatory = $true)][string]$Gate,
        [Parameter(Mandatory = $true)][string]$TestId
    )

    $directory = Join-Path (Get-DiagCoreRepoRoot) "local\$Gate-$TestId-$(Get-Date -Format 'yyyyMMdd-HHmmss')"
    New-Item -ItemType Directory -Force -Path $directory | Out-Null
    New-Item -ItemType Directory -Force -Path (Join-Path $directory 'screenshots') | Out-Null
    return $directory
}

function Start-DiagCoreApp {
    param(
        [Parameter(Mandatory = $true)][string]$DataDirectory,
        [string[]]$ApplicationArguments = @()
    )

    $exe = Assert-DiagCoreBuild

    Write-Host ''
    Write-Host "App:      $exe"
    Write-Host "Data:     $DataDirectory"
    Write-Host ''

    # Varje testkörning får en egen datakatalog: loggar, databas och bevis hamnar
    # under local\ (Git-ignorerat) i stället för i den vanliga profilen.
    $env:DIAGCORE_DATA_DIRECTORY = $DataDirectory

    if ($ApplicationArguments.Count -gt 0) {
        & $exe @ApplicationArguments
    }
    else {
        & $exe
    }
}

function Write-EvidenceHint {
    param(
        [Parameter(Mandatory = $true)][string]$TestId,
        [Parameter(Mandatory = $true)][string]$Description,
        [Parameter(Mandatory = $true)][string]$DataDirectory,
        [string]$Adapter = 'VAS 6154A USB',
        [string]$Transport = 'VW D-PDU OS 34.0.0'
    )

    Write-Host ''
    Write-Host '=== Appen avslutad ===' -ForegroundColor Cyan
    Write-Host ''
    Write-Host 'Samla bevis:'
    Write-Host ("  .\tools\CollectEvidence\CollectEvidence.ps1 -TestId {0} -DataDir '{1}' " -f $TestId, $DataDirectory) -NoNewline
    Write-Host ("-Description '{0}' -Adapter '{1}' -Transport '{2}'" -f $Description, $Adapter, $Transport)
    Write-Host ''
}
