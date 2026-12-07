#Requires -Version 5.1
<#
.SYNOPSIS
    Diagnoses why a legacy kernel driver is blocked on Windows 11, and optionally
    disables the Windows Driver Policy that blocks it.

.DESCRIPTION
    Since the April/July 2026 security updates Windows enforces a new kernel policy:
    only drivers signed through the Windows Hardware Compatibility Program (WHCP),
    plus a Microsoft allow list, may load. Drivers from the old cross-signing program
    are blocked, which is what happens to the 2012 Drew Technologies dtmonpro.sys
    used by the MongoosePro JLR.

    `-Action Status` is read-only. It reports the OS build, Memory Integrity, the
    policy files on disk, the Code Integrity events that name a blocked driver, and
    the signature of the driver in question.

    `-Action Remove` asks Windows to remove the enforcement policy through the
    documented CiTool command. It never edits or renames policy files itself, because
    that is unsupported and Windows may restore them. If Windows refuses with
    0x80070005 it prints the documented fallback and stops.

    Removing the policy weakens a system-wide protection: every legacy cross-signed
    driver becomes loadable again, not only this one. Read the Microsoft notes linked
    below before deciding.

.PARAMETER Action
    Status (default) or Remove.

.PARAMETER Driver
    Kernel driver file names to look for in the Code Integrity log and to inspect.
    Defaults to dtmonpro.sys.

.EXAMPLE
    .\tools\WindowsDriverPolicy.ps1

.EXAMPLE
    # Elevated terminal
    .\tools\WindowsDriverPolicy.ps1 -Action Remove

.NOTES
    https://support.microsoft.com/en-us/windows/hardware/drivers/the-windows-driver-policy
    https://learn.microsoft.com/en-us/windows/security/application-security/application-control/app-control-for-business/operations/inbox-appcontrol-policies
#>
[CmdletBinding()]
param(
    [ValidateSet('Status', 'Remove')]
    [string] $Action = 'Status',

    [string[]] $Driver = @('dtmonpro.sys')
)

$ErrorActionPreference = 'Stop'

# Microsoft Windows Cross Certificates for Code Integrity Exceptions Policy.
$EnforcePolicy = '{8F9CB695-5D48-48D6-A329-7202B44607E3}'
$AuditPolicy = '{784C4414-79F4-4C32-A6A5-F0FB42A51D0D}'
$CiLog = 'Microsoft-Windows-CodeIntegrity/Operational'

function Test-IsAdmin {
    $identity = [Security.Principal.WindowsIdentity]::GetCurrent()
    $principal = New-Object Security.Principal.WindowsPrincipal($identity)
    return $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
}

function Write-Section {
    param([string] $Text)
    Write-Host ''
    Write-Host "== $Text" -ForegroundColor Cyan
}

function Get-OperatingSystemInfo {
    Write-Section 'Windows'
    $os = Get-CimInstance -ClassName Win32_OperatingSystem
    Write-Host ("  {0} build {1}" -f $os.Caption, $os.BuildNumber)
    $updates = Get-HotFix -ErrorAction SilentlyContinue |
        Sort-Object InstalledOn -Descending |
        Select-Object -First 3
    foreach ($update in $updates) {
        Write-Host ("  latest: {0} ({1:yyyy-MM-dd})" -f $update.HotFixID, $update.InstalledOn)
    }
}

function Get-MemoryIntegrityInfo {
    Write-Section 'Memory integrity (HVCI)'
    $key = 'HKLM:\SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity'
    $enabled = (Get-ItemProperty -Path $key -Name Enabled -ErrorAction SilentlyContinue).Enabled
    Write-Host ("  registry Enabled : {0}" -f ($(if ($null -eq $enabled) { 'not set' } else { $enabled })))

    try {
        $guard = Get-CimInstance -Namespace root\Microsoft\Windows\DeviceGuard -ClassName Win32_DeviceGuard
        Write-Host ("  VBS status       : {0} (2 = running)" -f $guard.VirtualizationBasedSecurityStatus)
        Write-Host ("  services running : {0}" -f ($guard.SecurityServicesRunning -join ', '))
    }
    catch {
        Write-Host '  VBS status       : could not be read'
    }
    Write-Host '  Note: this policy is separate from memory integrity. Turning memory'
    Write-Host '  integrity off does not unblock a driver blocked by the Windows Driver Policy.'
}

function Get-PolicyFileInfo {
    Write-Section 'Policy files on disk'
    $roots = @(
        (Join-Path $env:windir 'System32\CodeIntegrity\CiPolicies\Active'),
        (Join-Path $env:windir 'System32\CodeIntegrity\CiPolicies\Reserved')
    )
    $found = $false
    foreach ($root in $roots) {
        foreach ($name in @($EnforcePolicy, $AuditPolicy)) {
            $path = Join-Path $root "$name.cip"
            if (Test-Path -LiteralPath $path) {
                $item = Get-Item -LiteralPath $path
                Write-Host ("  {0}  {1} bytes  {2}" -f $path, $item.Length, $item.LastWriteTime)
                $found = $true
            }
        }
    }
    if (-not $found) {
        Write-Host '  neither policy file is present where Windows keeps them'
    }
}

function Get-CiToolInfo {
    Write-Section 'CiTool inventory'
    if (-not (Test-IsAdmin)) {
        Write-Host '  skipped: CiTool --list-policies needs an elevated terminal'
        return
    }

    $json = & "$env:windir\System32\CiTool.exe" -lp -json 2>&1
    if ($LASTEXITCODE -ne 0) {
        Write-Host ("  CiTool failed: {0}" -f $json)
        return
    }

    try {
        $policies = ($json | Out-String | ConvertFrom-Json).Policies
    }
    catch {
        Write-Host '  CiTool output could not be parsed'
        return
    }

    foreach ($policy in $policies) {
        if ($policy.PolicyID -notin @($EnforcePolicy.Trim('{}'), $AuditPolicy.Trim('{}'))) { continue }
        $mode = if ($policy.IsEnforced -and $policy.IsAuthorized) { 'ENFORCED' }
                elseif ($policy.IsEnforced) { 'enforced, not authorized' }
                else { 'audit / not enforced' }
        Write-Host ("  {0}  {1}" -f $policy.PolicyID, $mode)
        Write-Host ("    {0}" -f $policy.FriendlyName)
    }
}

function Get-BlockedDriverEvents {
    Write-Section 'Code Integrity events'
    if (-not (Get-WinEvent -ListLog $CiLog -ErrorAction SilentlyContinue)) {
        Write-Host '  the CodeIntegrity operational log is not available'
        return
    }

    $events = Get-WinEvent -LogName $CiLog -MaxEvents 500 -ErrorAction SilentlyContinue |
        Where-Object { $_.Id -in 3076, 3077 }

    if (-not $events) {
        Write-Host '  no 3076/3077 events in the last 500 entries'
        return
    }

    $rows = foreach ($event in $events) {
        $xml = [xml] $event.ToXml()
        $data = $xml.Event.EventData.Data
        $file = ($data | Where-Object { $_.Name -eq 'File Name' }).'#text'
        $policy = ($data | Where-Object { $_.Name -eq 'PolicyName' }).'#text'
        [pscustomobject] @{
            Time    = $event.TimeCreated.ToString('yyyy-MM-dd HH:mm:ss')
            EventId = $event.Id
            Driver  = Split-Path -Leaf $file
            Blocked = ($event.Id -eq 3077)
            Policy  = $policy
        }
    }

    $rows | Sort-Object Time -Descending | Select-Object -First 15 |
        Format-Table -AutoSize | Out-String -Width 200 | Write-Host
}

function Get-DriverSignatureInfo {
    param([string[]] $Name)

    Write-Section 'Driver signatures'
    foreach ($name in $Name) {
        $path = Join-Path $env:windir "System32\drivers\$name"
        if (-not (Test-Path -LiteralPath $path)) {
            Write-Host ("  {0}: not installed" -f $name)
            continue
        }

        $item = Get-Item -LiteralPath $path
        $signature = Get-AuthenticodeSignature -LiteralPath $path
        Write-Host ("  {0}" -f $path)
        Write-Host ("    size      : {0} bytes, modified {1:yyyy-MM-dd}" -f $item.Length, $item.LastWriteTime)
        Write-Host ("    status    : {0}" -f $signature.Status)
        if ($signature.SignerCertificate) {
            Write-Host ("    signer    : {0}" -f $signature.SignerCertificate.Subject)
            Write-Host ("    algorithm : {0}" -f $signature.SignerCertificate.SignatureAlgorithm.FriendlyName)
            Write-Host ("    expires   : {0:yyyy-MM-dd}" -f $signature.SignerCertificate.NotAfter)
        }
        Write-Host '    A sha1RSA signature from the cross-signing era is exactly what the'
        Write-Host '    Windows Driver Policy blocks; WHCP-signed drivers are sha256RSA.'
    }
}

function Invoke-RemovePolicy {
    Write-Section 'Remove the enforcement policy'

    if (-not (Test-IsAdmin)) {
        Write-Host '  this needs an elevated terminal; nothing was changed' -ForegroundColor Yellow
        return
    }

    Write-Host '  This disables the Windows Driver Policy for the whole system.' -ForegroundColor Yellow
    Write-Host '  Every legacy cross-signed driver becomes loadable again, and Windows' -ForegroundColor Yellow
    Write-Host '  may re-apply the policy with a later update.' -ForegroundColor Yellow
    Write-Host '  Nothing is changed until the CiTool command below returns 0.'
    Write-Host ''

    $citool = Join-Path $env:windir 'System32\CiTool.exe'
    $output = & $citool --remove-policy $EnforcePolicy 2>&1
    $code = $LASTEXITCODE
    Write-Host ("  output   : {0}" -f ($output | Out-String).Trim())
    Write-Host ("  exit code: {0}" -f $code)

    if ($code -eq 0) {
        Write-Host ''
        Write-Host '  Policy removal accepted. Restart the machine, then check that the device' -ForegroundColor Green
        Write-Host '  leaves code 39 and that AudiAI.Bridge32 --probe returns STATUS_NOERROR.' -ForegroundColor Green
        return
    }

    Write-Host ''
    Write-Host '  Windows refused (0x80070005 means access denied). The documented' -ForegroundColor Yellow
    Write-Host '  fallback disables Secure Boot, deletes the .cip file from the EFI system' -ForegroundColor Yellow
    Write-Host '  partition and removes the Reserved copy. That is unsupported, may be undone' -ForegroundColor Yellow
    Write-Host '  by the next update, and is not performed by this script.' -ForegroundColor Yellow
    Write-Host '  Decide that step manually, with a backup, or use a WHCP-signed interface.' -ForegroundColor Yellow
}

try {
    Get-OperatingSystemInfo
    Get-MemoryIntegrityInfo
    Get-PolicyFileInfo
    Get-CiToolInfo
    Get-BlockedDriverEvents
    Get-DriverSignatureInfo -Name $Driver

    if ($Action -eq 'Remove') {
        Invoke-RemovePolicy
    }
    else {
        Write-Section 'What to do'
        Write-Host '  Preferred: use an interface whose driver is WHCP signed (sha256RSA,'
        Write-Host '  signed after 2015). Nothing on the system has to be weakened.'
        Write-Host ''
        Write-Host '  Otherwise, in an elevated terminal:'
        Write-Host ('    .\tools\WindowsDriverPolicy.ps1 -Action Remove')
        Write-Host '  Restart afterwards. See DEVELOPMENT.md for the evidence trail.'
    }
}
catch {
    Write-Host ''
    Write-Host ("Failed: {0}" -f $_.Exception.Message) -ForegroundColor Red
    exit 1
}
