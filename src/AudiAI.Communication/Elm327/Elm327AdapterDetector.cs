using System;
using System.Collections.Generic;
using System.Management;
using System.Threading.Tasks;
using AudiAI.Core.Models;

namespace AudiAI.Communication.Elm327;

/// <summary>
/// Detects ELM327/STN-based adapters via Windows device enumeration.
/// Transport-agnostic: works with Bluetooth SPP, BLE, USB, and Wi-Fi adapters
/// that expose a serial port or network endpoint.
/// </summary>
public class Elm327AdapterDetector
{
    private static readonly string[] Elm327VidPidMarkers =
    [
        "VID_1A86&PID_7523", // CH340/CH341 (common in cheap ELM327 clones)
        "VID_0403&PID_6001", // FTDI FT232R (common in STN1110/STN2120)
        "VID_10C4&PID_EA60", // Silicon Labs CP210x (common in ELM327)
        "VID_067B&PID_2303", // Prolific PL2303 (common in ELM327)
    ];

    private static readonly string[] Elm327NameMarkers =
    [
        "ELM327",
        "STN1110",
        "STN1120",
        "STN1130",
        "STN1140",
        "STN1170",
        "STN2120",
        "STN2140",
        "STN2150",
        "OBDLink",
        "VGate",
        "Konnwei",
        "KONNWEI",
        "ELM 327",
        "ELM-327",
    ];

    private static readonly string[] BleServiceUuids =
    [
        "0000180D-0000-1000-8000-00805F9B34FB", // Heart Rate (some OBD dongles misuse this)
        "0000FFE0-0000-1000-8000-00805F9B34FB", // Nordic UART Service (common in BLE ELM327)
        "0000FFE5-0000-1000-8000-00805F9B34FB", // HM-10/11 custom service
        "49535343-FE7D-4AE5-8FA9-9FAFD205E455", // Generic BLE serial
    ];

    public virtual async Task<IReadOnlyList<DiagnosticInterfaceDescriptor>> DiscoverAsync()
    {
        var descriptors = new List<DiagnosticInterfaceDescriptor>();

        // 1. Serial port (COM) enumeration - covers USB, Bluetooth SPP, virtual COM
        descriptors.AddRange(await DiscoverSerialPortsAsync());

        // 2. Bluetooth device enumeration (classic/BR/EDR) - covers SPP
        descriptors.AddRange(await DiscoverBluetoothClassicAsync());

        // 3. BLE device enumeration - covers BLE ELM327
        descriptors.AddRange(await DiscoverBleAsync());

        // 4. Network (Wi-Fi) enumeration - covers Wi-Fi ELM327 (e.g., OBDLink MX WiFi)
        descriptors.AddRange(await DiscoverNetworkAsync());

        return descriptors
            .OrderBy(d => d.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private async Task<List<DiagnosticInterfaceDescriptor>> DiscoverSerialPortsAsync()
    {
        var descriptors = new List<DiagnosticInterfaceDescriptor>();

        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT DeviceID, Name, PNPDeviceID, Description FROM Win32_SerialPort");
            foreach (ManagementObject port in await Task.Run(() => searcher.Get()))
            {
                var deviceId = port["PNPDeviceID"]?.ToString() ?? string.Empty;
                var name = port["Name"]?.ToString() ?? string.Empty;
                var description = port["Description"]?.ToString() ?? string.Empty;
                var comPort = port["DeviceID"]?.ToString() ?? string.Empty;

                if (string.IsNullOrWhiteSpace(comPort))
                {
                    continue;
                }

                var isElm327 = Elm327VidPidMarkers.Any(m => deviceId.Contains(m, StringComparison.OrdinalIgnoreCase)) ||
                               Elm327NameMarkers.Any(m => name.Contains(m, StringComparison.OrdinalIgnoreCase) ||
                                                            description.Contains(m, StringComparison.OrdinalIgnoreCase));

                var availability = isElm327 ? InterfaceAvailability.DevicePresent : InterfaceAvailability.DriverReady;
                var reason = isElm327
                    ? $"ELM327/STN marker detected on {comPort}. Kommunikation är inte verifierad."
                    : $"Seriell port {comPort} hittad. Ingen ELM327-markeringsidentifiering.";

                descriptors.Add(new DiagnosticInterfaceDescriptor
                {
                    Id = $"elm327:serial:{comPort}",
                    DisplayName = isElm327 ? $"ELM327 ({comPort})" : $"Seriell port ({comPort})",
                    Technology = "ELM327",
                    Vendor = ExtractVendor(name, description),
                    LibraryPath = comPort,
                    UsbDevicePath = deviceId,
                    Availability = availability,
                    StatusReason = reason,
                    HasUnambiguousElm327Serial = isElm327
                });
            }
        }
        catch (Exception ex) when (ex is ManagementException or UnauthorizedAccessException or System.IO.IOException)
        {
            // WMI unavailable or access denied - silently continue
        }

        return descriptors;
    }

    private async Task<List<DiagnosticInterfaceDescriptor>> DiscoverBluetoothClassicAsync()
    {
        var descriptors = new List<DiagnosticInterfaceDescriptor>();

        try
        {
            using var searcher = new ManagementObjectSearcher("SELECT DeviceID, Name, PNPDeviceID FROM Win32_PnPEntity WHERE (ClassGuid = '{e0cbf06c-cd8b-4647-bb8a-263b43f0f974}' OR Service = 'BTHPORT') AND (PNPDeviceID LIKE '%VID_%' OR Name LIKE '%ELM%' OR Name LIKE '%STN%' OR Name LIKE '%OBD%' OR Name LIKE '%Konnwei%')");
            foreach (ManagementObject device in await Task.Run(() => searcher.Get()))
            {
                var deviceId = device["PNPDeviceID"]?.ToString() ?? string.Empty;
                var name = device["Name"]?.ToString() ?? string.Empty;

                if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(deviceId))
                {
                    continue;
                }

                var isElm327 = Elm327NameMarkers.Any(m => name.Contains(m, StringComparison.OrdinalIgnoreCase));

                descriptors.Add(new DiagnosticInterfaceDescriptor
                {
                    Id = $"elm327:btclassic:{deviceId}",
                    DisplayName = isElm327 ? $"ELM327 Bluetooth ({name})" : $"Bluetooth-enhet ({name})",
                    Technology = "ELM327",
                    Vendor = ExtractVendor(name, string.Empty),
                    LibraryPath = deviceId,
                    Availability = isElm327 ? InterfaceAvailability.DevicePresent : InterfaceAvailability.DriverReady,
                    StatusReason = isElm327
                        ? $"ELM327/STN Bluetooth-enhet hittad: {name}. Kommunikation är inte verifierad."
                        : $"Bluetooth-enhet hittad: {name}. Ingen ELM327-markeringsidentifiering.",
                    HasUnambiguousElm327Bluetooth = isElm327
                });
            }
        }
        catch (Exception ex) when (ex is ManagementException or UnauthorizedAccessException or System.IO.IOException)
        {
            // WMI unavailable - silently continue
        }

        return descriptors;
    }

    private async Task<List<DiagnosticInterfaceDescriptor>> DiscoverBleAsync()
    {
        var descriptors = new List<DiagnosticInterfaceDescriptor>();

        try
        {
            // Use WMI to find Bluetooth LE devices
            using var searcher = new ManagementObjectSearcher("SELECT DeviceID, Name, PNPDeviceID FROM Win32_PnPEntity WHERE (PNPDeviceID LIKE '%BLE%' OR PNPDeviceID LIKE '%Bluetooth%') AND (Name LIKE '%ELM%' OR Name LIKE '%STN%' OR Name LIKE '%OBD%' OR Name LIKE '%Konnwei%' OR Name LIKE '%VGate%' OR Name LIKE '%OBDLink%')");
            foreach (ManagementObject device in await Task.Run(() => searcher.Get()))
            {
                var deviceId = device["PNPDeviceID"]?.ToString() ?? string.Empty;
                var name = device["Name"]?.ToString() ?? string.Empty;

                if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(deviceId))
                {
                    continue;
                }

                var isElm327 = Elm327NameMarkers.Any(m => name.Contains(m, StringComparison.OrdinalIgnoreCase));

                descriptors.Add(new DiagnosticInterfaceDescriptor
                {
                    Id = $"elm327:ble:{deviceId}",
                    DisplayName = isElm327 ? $"ELM327 BLE ({name})" : $"BLE-enhet ({name})",
                    Technology = "ELM327",
                    Vendor = ExtractVendor(name, string.Empty),
                    LibraryPath = deviceId,
                    Availability = isElm327 ? InterfaceAvailability.DevicePresent : InterfaceAvailability.DriverReady,
                    StatusReason = isElm327
                        ? $"ELM327/STN BLE-enhet hittad: {name}. Kommunikation är inte verifierad."
                        : $"BLE-enhet hittad: {name}. Ingen ELM327-markeringsidentifiering.",
                    HasUnambiguousElm327Ble = isElm327
                });
            }
        }
        catch (Exception ex) when (ex is ManagementException or UnauthorizedAccessException or System.IO.IOException)
        {
            // WMI unavailable - silently continue
        }

        return descriptors;
    }

    private async Task<List<DiagnosticInterfaceDescriptor>> DiscoverNetworkAsync()
    {
        var descriptors = new List<DiagnosticInterfaceDescriptor>();

        // Common OBD Wi-Fi adapter IPs and hostnames
        var knownHosts = new[]
        {
            ("192.168.0.10", "OBDLink MX WiFi"),
            ("192.168.1.1", "Generic OBD WiFi"),
            ("192.168.4.1", "ESP32/ELM327 WiFi AP"),
        };

        foreach (var (ip, defaultName) in knownHosts)
        {
            try
            {
                // Quick TCP port 35000 check (common for OBD Wi-Fi)
                using var client = new System.Net.Sockets.TcpClient();
                var connectTask = client.ConnectAsync(ip, 35000);
                var timeoutTask = Task.Delay(500);
                if (await Task.WhenAny(connectTask, timeoutTask) == connectTask && client.Connected)
                {
                    descriptors.Add(new DiagnosticInterfaceDescriptor
                    {
                        Id = $"elm327:wifi:{ip}",
                        DisplayName = $"{defaultName} ({ip})",
                        Technology = "ELM327",
                        Vendor = "Unknown",
                        LibraryPath = ip,
                        Availability = InterfaceAvailability.DevicePresent,
                        StatusReason = $"Wi-Fi OBD-adapter svarar på {ip}:35000. Kommunikation är inte verifierad."
                    });
                }
            }
            catch
            {
                // Ignore connection failures
            }
        }

        return descriptors;
    }

    private static string ExtractVendor(string name, string description)
    {
        var text = $"{name} {description}".ToUpperInvariant();

        if (text.Contains("KONNWEI") || text.Contains("KONNWEI"))
            return "Konnwei";
        if (text.Contains("VLINK") || text.Contains("VGATE"))
            return "VGate";
        if (text.Contains("OBDLINK"))
            return "OBDLink";
        if (text.Contains("STN"))
            return "STN";
        if (text.Contains("ELM"))
            return "ELM Electronics";

        return "Unknown";
    }
}