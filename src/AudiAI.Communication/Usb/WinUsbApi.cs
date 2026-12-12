using System;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace AudiAI.Communication.Usb;

/// <summary>
/// P/Invoke signatures for WinUSB (winusb.dll) and the kernel32 CreateFile used to open
/// the device. See: https://learn.microsoft.com/en-us/windows-hardware/drivers/ddi/_winusb/
/// </summary>
internal static partial class WinUsbApi
{
    // WinUSB handle type - nint (WINUSB_INTERFACE_HANDLE is a void*)

    // CreateFile constants (kernel32.dll)
    internal const uint GENERIC_READ = 0x80000000;
    internal const uint GENERIC_WRITE = 0x40000000;
    internal const uint FILE_SHARE_READ = 0x00000001;
    internal const uint FILE_SHARE_WRITE = 0x00000002;
    internal const uint OPEN_EXISTING = 3;
    internal const uint FILE_ATTRIBUTE_NORMAL = 0x80;
    internal const uint FILE_FLAG_OVERLAPPED = 0x40000000;

    /// <summary>Opens the USB device node (e.g. \\?\usb#vid_103a&amp;pid_6154#...).</summary>
    [LibraryImport("kernel32.dll", EntryPoint = "CreateFileW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    internal static partial SafeFileHandle CreateFile(
        string lpFileName,
        uint dwDesiredAccess,
        uint dwShareMode,
        nint lpSecurityAttributes,
        uint dwCreationDisposition,
        uint dwFlagsAndAttributes,
        nint hTemplateFile);

    // WinUSB error codes
    internal const int WINUSB_ERROR_SUCCESS = 0;
    internal const int WINUSB_ERROR_INVALID_HANDLE = 6;
    internal const int WINUSB_ERROR_DEVICE_NOT_FOUND = 1168;
    internal const int WINUSB_ERROR_INVALID_PARAMETER = 87;
    internal const int WINUSB_ERROR_NO_MORE_ITEMS = 259;
    internal const int WINUSB_ERROR_IO_PENDING = 997;
    internal const int WINUSB_ERROR_IO_INCOMPLETE = 996;
    internal const int WINUSB_ERROR_SEM_TIMEOUT = 121;
    internal const int WINUSB_ERROR_PIPE_NOT_FOUND = 1168;

    // Pipe types
    internal const int USB_ENDPOINT_TYPE_CONTROL = 0;
    internal const int USB_ENDPOINT_TYPE_ISOCHRONOUS = 1;
    internal const int USB_ENDPOINT_TYPE_BULK = 2;
    internal const int USB_ENDPOINT_TYPE_INTERRUPT = 3;

    // Pipe policies
    internal const int PIPE_TRANSFER_TIMEOUT = 1;
    internal const int PIPE_AUTO_CLEAR_STALL = 2;
    internal const int PIPE_IGNORE_SHORT_PACKETS = 3;
    internal const int PIPE_ALLOW_PARTIAL_READS = 4;
    internal const int PIPE_MAXIMUM_TRANSFER_SIZE = 5;
    internal const int PIPE_RESET_PIPE_ON_ERROR = 6;

    // Power policies
    internal const int AUTO_SUSPEND = 1;
    internal const int SUSPEND_DELAY = 2;

    /// <summary>
    /// Initializes WinUSB for the given device handle.
    /// </summary>
    [LibraryImport("winusb.dll", SetLastError = true)]
    internal static partial BOOL WinUsb_Initialize(
        nint DeviceHandle,
        out nint InterfaceHandle);

    /// <summary>
    /// Frees the WinUSB interface handle.
    /// </summary>
    [LibraryImport("winusb.dll", SetLastError = true)]
    internal static partial BOOL WinUsb_Free(nint InterfaceHandle);

    /// <summary>
    /// Gets the associated interface for a given interface index.
    /// </summary>
    [LibraryImport("winusb.dll", SetLastError = true)]
    internal static partial BOOL WinUsb_GetAssociatedInterface(
        nint InterfaceHandle,
        byte AssociatedInterfaceIndex,
        out nint AssociatedInterfaceHandle);

    /// <summary>
    /// Gets the interface settings (number of endpoints, class, subclass, protocol).
    /// </summary>
    [LibraryImport("winusb.dll", SetLastError = true)]
    internal static partial BOOL WinUsb_QueryInterfaceSettings(
        nint InterfaceHandle,
        byte AlternateSettingNumber,
        out USB_INTERFACE_DESCRIPTOR UsbInterfaceDescriptor);

    /// <summary>
    /// Gets information about a specific pipe (endpoint).
    /// </summary>
    [LibraryImport("winusb.dll", SetLastError = true)]
    internal static partial BOOL WinUsb_QueryPipe(
        nint InterfaceHandle,
        byte AlternateSettingNumber,
        byte PipeIndex,
        out WINUSB_PIPE_INFORMATION PipeInformation);

    /// <summary>
    /// Reads data from a bulk or interrupt IN pipe.
    /// </summary>
    [LibraryImport("winusb.dll", SetLastError = true)]
    internal static partial BOOL WinUsb_ReadPipe(
        nint InterfaceHandle,
        byte PipeID,
        nint Buffer,
        uint BufferLength,
        out uint LengthTransferred,
        nint Overlapped);

    /// <summary>
    /// Writes data to a bulk or interrupt OUT pipe.
    /// </summary>
    [LibraryImport("winusb.dll", SetLastError = true)]
    internal static partial BOOL WinUsb_WritePipe(
        nint InterfaceHandle,
        byte PipeID,
        nint Buffer,
        uint BufferLength,
        out uint LengthTransferred,
        nint Overlapped);

    /// <summary>
    /// Performs a control transfer on the default control pipe (endpoint 0).
    /// </summary>
    [LibraryImport("winusb.dll", SetLastError = true)]
    internal static partial BOOL WinUsb_ControlTransfer(
        nint InterfaceHandle,
        WINUSB_SETUP_PACKET SetupPacket,
        nint Buffer,
        uint BufferLength,
        out uint LengthTransferred,
        nint Overlapped);

    /// <summary>
    /// Gets the current frame number (for isochronous transfers).
    /// </summary>
    [LibraryImport("winusb.dll", SetLastError = true)]
    internal static partial BOOL WinUsb_GetCurrentFrameNumber(
        nint InterfaceHandle,
        out uint CurrentFrameNumber);

    /// <summary>
    /// Sets the current frame number (for isochronous transfers).
    /// </summary>
    [LibraryImport("winusb.dll", SetLastError = true)]
    internal static partial BOOL WinUsb_SetCurrentFrameNumber(
        nint InterfaceHandle,
        uint CurrentFrameNumber);

    /// <summary>
    /// Gets the result of an overlapped operation.
    /// </summary>
    [LibraryImport("winusb.dll", SetLastError = true)]
    internal static partial BOOL WinUsb_GetOverlappedResult(
        nint InterfaceHandle,
        nint Overlapped,
        out uint LengthTransferred,
        BOOL Wait);

    /// <summary>
    /// Aborts all pending transfers on a pipe.
    /// </summary>
    [LibraryImport("winusb.dll", SetLastError = true)]
    internal static partial BOOL WinUsb_AbortPipe(
        nint InterfaceHandle,
        byte PipeID);

    /// <summary>
    /// Flushes a pipe (discards pending data).
    /// </summary>
    [LibraryImport("winusb.dll", SetLastError = true)]
    internal static partial BOOL WinUsb_FlushPipe(
        nint InterfaceHandle,
        byte PipeID);

    /// <summary>
    /// Sets a pipe policy.
    /// </summary>
    [LibraryImport("winusb.dll", SetLastError = true)]
    internal static partial BOOL WinUsb_SetPipePolicy(
        nint InterfaceHandle,
        byte PipeID,
        uint PolicyType,
        uint ValueLength,
        nint Value);

    /// <summary>
    /// Gets a pipe policy.
    /// </summary>
    [LibraryImport("winusb.dll", SetLastError = true)]
    internal static partial BOOL WinUsb_GetPipePolicy(
        nint InterfaceHandle,
        byte PipeID,
        uint PolicyType,
        out uint ValueLength,
        nint Value);

    /// <summary>
    /// Sets a power policy.
    /// </summary>
    [LibraryImport("winusb.dll", SetLastError = true)]
    internal static partial BOOL WinUsb_SetPowerPolicy(
        nint InterfaceHandle,
        uint PolicyType,
        uint ValueLength,
        nint Value);

    /// <summary>
    /// Gets a power policy.
    /// </summary>
    [LibraryImport("winusb.dll", SetLastError = true)]
    internal static partial BOOL WinUsb_GetPowerPolicy(
        nint InterfaceHandle,
        uint PolicyType,
        out uint ValueLength,
        nint Value);

    // Structures

    [StructLayout(LayoutKind.Sequential)]
    internal struct USB_INTERFACE_DESCRIPTOR
    {
        public byte bLength;
        public byte bDescriptorType;
        public byte bInterfaceNumber;
        public byte bAlternateSetting;
        public byte bNumEndpoints;
        public byte bInterfaceClass;
        public byte bInterfaceSubClass;
        public byte bInterfaceProtocol;
        public byte iInterface;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct WINUSB_PIPE_INFORMATION
    {
        public USB_PIPE_TYPE PipeType;
        public byte PipeId;
        public ushort MaximumPacketSize;
        public byte Interval;
    }

    internal enum USB_PIPE_TYPE : uint
    {
        Control = 0,
        Isochronous = 1,
        Bulk = 2,
        Interrupt = 3,
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct WINUSB_SETUP_PACKET
    {
        public byte RequestType;
        public byte Request;
        public ushort Value;
        public ushort Index;
        public ushort Length;
    }

    // BOOL type for P/Invoke
    internal enum BOOL : int
    {
        FALSE = 0,
        TRUE = 1,
    }

    // Overlapped structure for async I/O (not used in sync calls)
    [StructLayout(LayoutKind.Sequential)]
    internal struct OVERLAPPED
    {
        public nint Internal;
        public nint InternalHigh;
        public uint Offset;
        public uint OffsetHigh;
        public nint hEvent;
    }
}