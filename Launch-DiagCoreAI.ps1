# Launch-DiagCoreAI.ps1
# Launches the DiagCore AI unified diagnostic application with the required x86 J2534 host.
# Launcher-specific arguments (consumed by this script):
#   --simulate       Enable simulator mode (forwarded to app)
#   --no-splash      Disable splash screen (forwarded to app)
#   --log-level=X    Set log level (forwarded to app)
# All other arguments are forwarded unchanged to the application.

# Remove CmdletBinding to allow arbitrary arguments via $args
# [CmdletBinding()]
param()

$ErrorActionPreference = "Stop"

# Repository root (where this script lives)
$RepoRoot = Split-Path -Parent $MyInvocation.MyCommand.Definition

# Build configuration
$Configuration = "Release"
$TargetFramework = "net10.0"
$RuntimeId = "win-x86"

# Application paths
$AppProject = "src\AudiAI.App\AudiAI.App.csproj"
$AppExe = Join-Path $RepoRoot "src\AudiAI.App\bin\$Configuration\$TargetFramework-windows10.0.19041.0\AudiAI.App.exe"

# J2534 Host paths (x86 self-contained single-file publish)
$HostProject = "src\AudiAI.J2534Host\AudiAI.J2534Host.csproj"
$HostExe = Join-Path $RepoRoot "artifacts\j2534host\AudiAI.J2534Host.exe"

# Alternative host location (per-user install fallback)
$UserHostExe = Join-Path $env:LOCALAPPDATA "AudiAIDiagnostic\j2534host\AudiAI.J2534Host.exe"

# Parse arguments: separate launcher flags from application flags
$AppArgs = @()
$i = 0
while ($i -lt $args.Count) {
    $arg = $args[$i]
    if ($arg -eq "--simulate") {
        $AppArgs += "--simulate"
        $i++
    }
    elseif ($arg -eq "--no-splash") {
        $AppArgs += "--no-splash"
        $i++
    }
    elseif ($arg -like "--log-level*") {
        # Support both --log-level=Value and --log-level Value
        if ($arg -like "--log-level=*") {
            $AppArgs += $arg
        }
        elseif ($i + 1 -lt $args.Count -and $args[$i + 1] -notlike "--*") {
            $AppArgs += "--log-level=$($args[$i + 1])"
            $i += 2
        }
        else {
            throw "Missing value for --log-level"
        }
    }
    else {
        # Forward all other arguments unchanged (including --qualify-*, --simulate when passed directly, etc.)
        $AppArgs += $arg
        $i++
    }
}

Write-Host "=== DiagCore AI Unified Launcher ===" -ForegroundColor Cyan
Write-Host "Repository: $RepoRoot" -ForegroundColor Gray
Write-Host "Configuration: $Configuration" -ForegroundColor Gray

# Verify application executable exists
if (-not (Test-Path $AppExe)) {
    Write-Warning "Application executable not found at $AppExe"
    Write-Host "Building application..." -ForegroundColor Yellow
    dotnet publish $AppProject -c $Configuration -f $TargetFramework --self-contained false -o (Split-Path $AppExe) /p:PublishSingleFile=false
    if (-not (Test-Path $AppExe)) {
        throw "Failed to build application executable"
    }
}
Write-Host "[OK] Application: $AppExe" -ForegroundColor Green

# Verify J2534 host executable exists
$HostExeResolved = $null
if (Test-Path $HostExe) {
    $HostExeResolved = $HostExe
    Write-Host "[OK] J2534 Host (repo artifacts): $HostExe" -ForegroundColor Green
}
elseif (Test-Path $UserHostExe) {
    $HostExeResolved = $UserHostExe
    Write-Host "[OK] J2534 Host (user install): $UserHostExe" -ForegroundColor Green
}
else {
    Write-Warning "J2534 host not found at expected locations"
    Write-Host "Building J2534 host (x86 self-contained single-file)..." -ForegroundColor Yellow
    dotnet publish $HostProject -c $Configuration -r $RuntimeId --self-contained true -p:PublishSingleFile=true -o (Split-Path $HostExe)
    if (Test-Path $HostExe) {
        $HostExeResolved = $HostExe
        Write-Host "[OK] J2534 Host built: $HostExe" -ForegroundColor Green
    }
    else {
        throw "Failed to build J2534 host executable"
    }
}

# Verify host is 32-bit
$peBytes = [System.IO.File]::ReadAllBytes($HostExeResolved)
$peOffset = [BitConverter]::ToInt32($peBytes, 0x3C)
$machine = [BitConverter]::ToUInt16($peBytes, $peOffset + 4)
if ($machine -ne 0x014C) {
    throw "J2534 host is not a 32-bit executable (machine: 0x$($machine.ToString('X4')))"
}
Write-Host "[OK] J2534 Host verified as 32-bit (IMAGE_FILE_MACHINE_I386)" -ForegroundColor Green

# Set environment variable for J2534 host resolution
$env:AUDIAI_J2534_HOST_EXE = $HostExeResolved

Write-Host ""
Write-Host "Launching DiagCore AI..." -ForegroundColor Cyan
Write-Host "  App: $AppExe" -ForegroundColor Gray
Write-Host "  J2534 Host: $HostExeResolved" -ForegroundColor Gray
Write-Host "  Args: $($AppArgs -join ' ')" -ForegroundColor Gray
Write-Host ""

# Launch the application
$proc = Start-Process -FilePath $AppExe -ArgumentList $AppArgs -NoNewWindow -Wait -PassThru

Write-Host ""
Write-Host "Application exited with code: $($proc.ExitCode)" -ForegroundColor Cyan
exit $proc.ExitCode