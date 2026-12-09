# VAS 6154A USB-utredning — PowerShell-insamlings-skript
#
# Samlar in information om en inkopplad VAS 6154A-kabel via USB.
# Skrivskyddat: ändrar inget i systemet (inga ODIS-, drivrutins- eller Windows-inställningsändringar).
#
# Krav:
#   - Windows 11
#   - PowerShell 5.1 eller 7.x
#   - VAS 6154A inkopplad i USB-porten
#
# Körning:
#   .\tools\VAS6154A-USB-Investigate.ps1
#   .\tools\VAS6154A-USB-Investigate.ps1 | Out-File -FilePath "vas-usb-investigation.txt" -Encoding utf8

$ErrorActionPreference = "Continue"

Write-Host "========================================" -ForegroundColor Cyan
Write-Host "VAS 6154A USB-utredning" -ForegroundColor Cyan
Write-Host "Datum: $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')" -ForegroundColor Cyan
Write-Host "========================================" -ForegroundColor Cyan
Write-Host ""

# ---------------------------------------------------------------------------
# 1. USB-enheter med VID/PID
# ---------------------------------------------------------------------------
Write-Host "=== 1. USB-enheter ===" -ForegroundColor Yellow
$usbDevices = Get-PnpDevice -Class USB | Where-Object { $_.FriendlyName -like "*VAS*" -or $_.InstanceId -like "*VID_103A*" -or $_.InstanceId -like "*6154*" } | Select-Object Name, InstanceId, Status, Class
if ($usbDevices) {
    $usbDevices | Format-Table -AutoSize
} else {
    Write-Host "Inga VAS 6154 USB-enheter hittade i USB-klassen." -ForegroundColor Yellow
}
Write-Host ""

# ---------------------------------------------------------------------------
# 2. Alla PnP-enheter som matchar VAS / 6154 / VID_103A
# ---------------------------------------------------------------------------
Write-Host "=== 2. PnP-enheter (VAS / 6154 / VID_103A) ===" -ForegroundColor Yellow
$vasDevices = Get-PnpDevice | Where-Object { $_.FriendlyName -like "*VAS*" -or $_.InstanceId -like "*VID_103A*" -or $_.InstanceId -like "*6154*" -or $_.FriendlyName -like "*6154*" }
if ($vasDevices) {
    foreach ($dev in $vasDevices) {
        Write-Host "Enhet: $($dev.FriendlyName)" -ForegroundColor Green
        Write-Host "  InstanceId : $($dev.InstanceId)"
        Write-Host "  Status     : $($dev.Status)"
        Write-Host "  Klass      : $($dev.Class)"

        # Hämta egenskaper (Hardware IDs, drivrutin, etc.)
        $props = Get-PnpDeviceProperty -InstanceId $dev.InstanceId | Where-Object {
            $_.Key -like "*HardwareId*" -or $_.Key -like "*Driver*" -or $_.Key -like "*Provider*" -or $_.Key -like "*Version*" -or $_.Key -like "*Date*"
        } | Select-Object Key, Data
        if ($props) {
            $props | Format-List -AutoSize
        }
        Write-Host ""
    }
} else {
    Write-Host "Inga matchande PnP-enheter hittades." -ForegroundColor Yellow
}
Write-Host ""

# ---------------------------------------------------------------------------
# 3. Nätverksadaptrar
# ---------------------------------------------------------------------------
Write-Host "=== 3. Nätverksadaptrar ===" -ForegroundColor Yellow
$netAdapters = Get-NetAdapter | Where-Object { $_.Name -like "*VAS*" -or $_.InterfaceDescription -like "*VAS*" -or $_.InterfaceDescription -like "*6154*" -or $_.InterfaceDescription -like "*RNDIS*" }
if ($netAdapters) {
    foreach ($na in $netAdapters) {
        Write-Host "Adapter: $($na.Name)" -ForegroundColor Green
        Write-Host "  Beskrivning    : $($na.InterfaceDescription)"
        Write-Host "  Status         : $($na.Status)"
        Write-Host "  MAC-adress     : $($na.MacAddress)"
        Write-Host "  Länkhastighet  : $($na.LinkSpeed)"

        # IP-konfiguration för denna adapter
        $ipProps = Get-NetIPConfiguration -InterfaceAlias $na.Name | Select-Object IPv4Address, IPv6Address, DNSServer
        if ($ipProps) {
            $ipProps | Format-List -AutoSize
        }
        Write-Host ""
    }
} else {
    Write-Host "Inga matchande nätverksadaptrar hittades." -ForegroundColor Yellow
}
Write-Host ""

# ---------------------------------------------------------------------------
# 4. Alla nätverksadaptrar med IP (för att hitta VAS IP om den heter annat)
# ---------------------------------------------------------------------------
Write-Host "=== 4. Alla nätverksadaptrar med IP-konfiguration ===" -ForegroundColor Yellow
Get-NetIPConfiguration | Where-Object { $_.IPv4Address } | Select-Object InterfaceAlias, IPv4Address, IPv6Address, DNSServer | Format-Table -AutoSize
Write-Host ""

# ---------------------------------------------------------------------------
# 5. TCP-anslutningar och lyssnande portar
# ---------------------------------------------------------------------------
Write-Host "=== 5. TCP-anslutningar (lyssnande portar) ===" -ForegroundColor Yellow
$tcpListeners = Get-NetTCPConnection -State Listen | Select-Object LocalAddress, LocalPort, State, OwningProcess | Format-Table -AutoSize
if ($tcpListeners) {
    $tcpListeners
} else {
    Write-Host "Inga lyssnande TCP-portar hittades." -ForegroundColor Yellow
}
Write-Host ""

# ---------------------------------------------------------------------------
# 6. Port 13400 specifikt
# ---------------------------------------------------------------------------
Write-Host "=== 6. Port 13400 (DoIP) ===" -ForegroundColor Yellow
$port13400 = Get-NetTCPConnection -LocalPort 13400 -ErrorAction SilentlyContinue
if ($port13400) {
    $port13400 | Select-Object LocalAddress, LocalPort, State, OwningProcess | Format-List
} else {
    Write-Host "Port 13400 lyssnar inte." -ForegroundColor Yellow
}
Write-Host ""

Write-Host "========================================" -ForegroundColor Cyan
Write-Host "Utredning avslutad" -ForegroundColor Cyan
Write-Host "========================================" -ForegroundColor Cyan
