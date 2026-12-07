using System.Management;

namespace AudiAI.Communication.Vas;

/// <summary>
/// Enumerates present Plug and Play devices through the documented WMI provider.
/// Read-only: it queries device metadata and never touches ODIS or a vendor API.
/// </summary>
public sealed class WindowsPnpDeviceEnumerator : IPnpDeviceEnumerator
{
    public IReadOnlyList<PnpDevice> GetDevices()
    {
        var devices = new List<PnpDevice>();

        try
        {
            using var searcher = new ManagementObjectSearcher(
                "SELECT Name, DeviceID, Status FROM Win32_PnPEntity");

            using var results = searcher.Get();
            foreach (ManagementObject device in results)
            {
                using (device)
                {
                    var name = device["Name"] as string ?? string.Empty;
                    if (name.Length == 0)
                    {
                        continue;
                    }

                    devices.Add(new PnpDevice(
                        name,
                        device["DeviceID"] as string ?? string.Empty,
                        device["Status"] as string ?? string.Empty));
                }
            }
        }
        catch (ManagementException)
        {
            // WMI can be unavailable on locked-down systems. Report "nothing found" instead of failing.
        }

        return devices;
    }
}
