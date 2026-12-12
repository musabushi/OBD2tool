using System;
using System.Runtime.InteropServices;

namespace AudiAI.Communication.Usb;

/// <summary>
/// Native SetupAPI methods (setupapi.dll) used to resolve USB device interface paths.
/// The detail-data buffer is passed as a raw pointer; the device path string starts
/// right after the 4-byte cbSize field.
/// </summary>
internal static partial class NativeMethods
{
    // Device interface GUID for USB devices (GUID_DEVINTERFACE_USB_DEVICE).
    internal static readonly Guid GUID_DEVINTERFACE_USB_DEVICE = new("A5DCBF10-6530-11D2-901F-00C04FB951ED");

    // Flags for SetupDiGetClassDevs
    internal const uint DIGCF_PRESENT = 0x00000002;
    internal const uint DIGCF_DEVICEINTERFACE = 0x00000010;

    [StructLayout(LayoutKind.Sequential)]
    internal struct SP_DEVICE_INTERFACE_DATA
    {
        public uint cbSize;
        public Guid InterfaceClassGuid;
        public uint Flags;
        public nint Reserved;
    }

    internal enum BOOL : int
    {
        FALSE = 0,
        TRUE = 1,
    }

    [LibraryImport("setupapi.dll", SetLastError = true, EntryPoint = "SetupDiGetClassDevsW")]
    internal static partial nint SetupDiGetClassDevs(
        ref Guid ClassGuid,
        nint Enumerator,
        nint hwndParent,
        uint Flags);

    [LibraryImport("setupapi.dll", SetLastError = true)]
    internal static partial BOOL SetupDiEnumDeviceInterfaces(
        nint DeviceInfoSet,
        nint DeviceInfoData,
        ref Guid InterfaceClassGuid,
        uint MemberIndex,
        ref SP_DEVICE_INTERFACE_DATA DeviceInterfaceData);

    [LibraryImport("setupapi.dll", SetLastError = true, EntryPoint = "SetupDiGetDeviceInterfaceDetailW")]
    internal static partial BOOL SetupDiGetDeviceInterfaceDetail(
        nint DeviceInfoSet,
        ref SP_DEVICE_INTERFACE_DATA DeviceInterfaceData,
        nint DeviceInterfaceDetailData,
        uint DeviceInterfaceDetailDataSize,
        out uint RequiredSize,
        nint DeviceInfoData);

    [LibraryImport("setupapi.dll", SetLastError = true)]
    internal static partial BOOL SetupDiDestroyDeviceInfoList(nint DeviceInfoSet);
}
