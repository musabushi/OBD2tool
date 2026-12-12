using System;
using System.Runtime.InteropServices;

namespace AudiAI.Communication.Usb;

/// <summary>
/// Resolves a WinUSB/USB device interface path (e.g. <c>\\?\usb#vid_103a&amp;pid_6154#...</c>)
/// from a PnP device ID.
/// </summary>
public interface IUsbDevicePathResolver
{
    string? ResolveDevicePath(string pnpDeviceId);
}

/// <summary>
/// Enumerates present USB device interfaces via SetupAPI (<c>setupapi.dll</c>).
/// </summary>
public sealed class SetupApiUsbDevicePathResolver : IUsbDevicePathResolver
{
    public string? ResolveDevicePath(string pnpDeviceId)
    {
        if (string.IsNullOrWhiteSpace(pnpDeviceId))
        {
            return null;
        }

        // Extract VID_xxxx&PID_xxxx (or fall back to the full PnP device ID) for matching.
        var searchToken = ExtractVidPidToken(pnpDeviceId) ?? pnpDeviceId;

        var interfaceGuid = NativeMethods.GUID_DEVINTERFACE_USB_DEVICE;
        var deviceInfoSet = NativeMethods.SetupDiGetClassDevs(
            ref interfaceGuid,
            nint.Zero,
            nint.Zero,
            NativeMethods.DIGCF_PRESENT | NativeMethods.DIGCF_DEVICEINTERFACE);

        if (deviceInfoSet == nint.Zero || deviceInfoSet == new nint(-1))
        {
            return null;
        }

        try
        {
            var interfaceData = new NativeMethods.SP_DEVICE_INTERFACE_DATA
            {
                cbSize = (uint)Marshal.SizeOf<NativeMethods.SP_DEVICE_INTERFACE_DATA>()
            };

            for (uint index = 0; ; index++)
            {
                if (NativeMethods.SetupDiEnumDeviceInterfaces(
                        deviceInfoSet,
                        nint.Zero,
                        ref interfaceGuid,
                        index,
                        ref interfaceData) == NativeMethods.BOOL.FALSE)
                {
                    break;
                }

                // Query required buffer size first.
                NativeMethods.SetupDiGetDeviceInterfaceDetail(
                    deviceInfoSet,
                    ref interfaceData,
                    nint.Zero,
                    0,
                    out var requiredSize,
                    nint.Zero);

                if (requiredSize == 0)
                {
                    continue;
                }

                var detailBuffer = Marshal.AllocHGlobal((int)requiredSize);
                try
                {
                    // cbSize of SP_DEVICE_INTERFACE_DETAIL_DATA_W is 8 on 64-bit, 6 on 32-bit.
                    Marshal.WriteInt32(detailBuffer, nint.Size == 8 ? 8 : 6);

                    if (NativeMethods.SetupDiGetDeviceInterfaceDetail(
                            deviceInfoSet,
                            ref interfaceData,
                            detailBuffer,
                            requiredSize,
                            out _,
                            nint.Zero) == NativeMethods.BOOL.FALSE)
                    {
                        continue;
                    }

                    // DevicePath starts immediately after the 4-byte cbSize field.
                    var devicePath = Marshal.PtrToStringUni(detailBuffer + 4);
                    if (!string.IsNullOrEmpty(devicePath) &&
                        devicePath.Contains(searchToken, StringComparison.OrdinalIgnoreCase))
                    {
                        return devicePath;
                    }
                }
                finally
                {
                    Marshal.FreeHGlobal(detailBuffer);
                }
            }

            return null;
        }
        finally
        {
            NativeMethods.SetupDiDestroyDeviceInfoList(deviceInfoSet);
        }
    }

    internal static string? ExtractVidPidToken(string pnpDeviceId)
    {
        var vidIndex = pnpDeviceId.IndexOf("VID_", StringComparison.OrdinalIgnoreCase);
        if (vidIndex < 0)
        {
            return null;
        }

        var end = pnpDeviceId.IndexOf('\\', vidIndex);
        return end > vidIndex ? pnpDeviceId[vidIndex..end] : pnpDeviceId[vidIndex..];
    }
}
