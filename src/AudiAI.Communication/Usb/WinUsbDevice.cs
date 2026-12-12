using System;
using System.Buffers;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using AudiAI.Core.Abstractions;
using Microsoft.Win32.SafeHandles;

namespace AudiAI.Communication.Usb;

/// <summary>
/// WinUSB device implementation using P/Invoke to winusb.dll. Opening the device is done
/// in <see cref="OpenAsync"/> (CreateFile on the device path, then WinUsb_Initialize),
/// so a single instance owns the whole lifetime of the device handle.
/// </summary>
internal sealed class WinUsbDevice : IUsbDevice
{
    private SafeFileHandle? _deviceHandle;
    private nint _handle;
    private bool _disposed;

    public bool IsOpen => !_disposed
        && _handle != nint.Zero
        && _deviceHandle is { IsClosed: false, IsInvalid: false };

    public byte? BulkInPipeId { get; private set; }
    public byte? BulkOutPipeId { get; private set; }
    public byte? InterruptInPipeId { get; private set; }

    public Task<OperationResult> OpenAsync(string devicePath, CancellationToken cancellationToken = default)
    {
        if (IsOpen)
        {
            return Task.FromResult(OperationResult.Ok("Already open."));
        }

        if (string.IsNullOrWhiteSpace(devicePath))
        {
            return Task.FromResult(OperationResult.Failed("USB device path is required."));
        }

        var handle = WinUsbApi.CreateFile(
            devicePath,
            WinUsbApi.GENERIC_READ | WinUsbApi.GENERIC_WRITE,
            WinUsbApi.FILE_SHARE_READ | WinUsbApi.FILE_SHARE_WRITE,
            nint.Zero,
            WinUsbApi.OPEN_EXISTING,
            WinUsbApi.FILE_ATTRIBUTE_NORMAL | WinUsbApi.FILE_FLAG_OVERLAPPED,
            nint.Zero);

        if (handle.IsInvalid)
        {
            var error = Marshal.GetLastWin32Error();
            return Task.FromResult(OperationResult.Failed(
                $"CreateFile failed for '{devicePath}': Win32 error {error}."));
        }

        if (WinUsbApi.WinUsb_Initialize(handle.DangerousGetHandle(), out var interfaceHandle) == WinUsbApi.BOOL.FALSE)
        {
            var error = Marshal.GetLastWin32Error();
            handle.Dispose();
            return Task.FromResult(OperationResult.Failed(
                $"WinUsb_Initialize failed: Win32 error {error}. Is the WinUSB driver bound to the device?"));
        }

        _deviceHandle = handle;
        _handle = interfaceHandle;

        try
        {
            DiscoverEndpoints();
        }
        catch (Exception ex)
        {
            CloseNative();
            return Task.FromResult(OperationResult.Failed(ex.Message));
        }

        return Task.FromResult(OperationResult.Ok());
    }

    public Task<OperationResult> CloseAsync(CancellationToken cancellationToken = default)
    {
        CloseNative();
        return Task.FromResult(OperationResult.Ok());
    }

    private void DiscoverEndpoints()
    {
        if (WinUsbApi.WinUsb_QueryInterfaceSettings(_handle, 0, out var interfaceDesc) == WinUsbApi.BOOL.FALSE)
        {
            var error = Marshal.GetLastWin32Error();
            throw new InvalidOperationException($"WinUsb_QueryInterfaceSettings failed with error {error}.");
        }

        for (byte i = 0; i < interfaceDesc.bNumEndpoints; i++)
        {
            if (WinUsbApi.WinUsb_QueryPipe(_handle, 0, i, out var pipeInfo) == WinUsbApi.BOOL.FALSE)
            {
                var error = Marshal.GetLastWin32Error();
                throw new InvalidOperationException($"WinUsb_QueryPipe({i}) failed with error {error}.");
            }

            var isIn = (pipeInfo.PipeId & 0x80) != 0;
            var pipeId = pipeInfo.PipeId;

            switch (pipeInfo.PipeType)
            {
                case WinUsbApi.USB_PIPE_TYPE.Bulk:
                    if (isIn)
                    {
                        BulkInPipeId = pipeId;
                    }
                    else
                    {
                        BulkOutPipeId = pipeId;
                    }
                    break;
                case WinUsbApi.USB_PIPE_TYPE.Interrupt:
                    if (isIn)
                    {
                        InterruptInPipeId = pipeId;
                    }
                    break;
            }
        }

        if (BulkInPipeId is null || BulkOutPipeId is null)
        {
            throw new InvalidOperationException("Required bulk endpoints not found on the USB device.");
        }
    }

    public Task<OperationResult<uint>> WritePipeAsync(
        byte pipeId,
        ReadOnlyMemory<byte> data,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
    {
        if (!IsOpen)
        {
            return Task.FromResult(OperationResult<uint>.Failed("Device not open."));
        }

        return Task.Run(
            () => ExecuteOverlappedPipe(
                pipeId,
                data.Pin(),
                (uint)data.Length,
                isRead: false,
                timeout,
                cancellationToken),
            cancellationToken);
    }

    public async Task<OperationResult<Memory<byte>>> ReadPipeAsync(
        byte pipeId,
        Memory<byte> buffer,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
    {
        if (!IsOpen)
        {
            return OperationResult<Memory<byte>>.Failed("Device not open.");
        }

        var transferResult = await Task.Run(
            () => ExecuteOverlappedPipe(
                pipeId,
                buffer.Pin(),
                (uint)buffer.Length,
                isRead: true,
                timeout,
                cancellationToken),
            cancellationToken).ConfigureAwait(false);

        if (!transferResult.Success)
        {
            return OperationResult<Memory<byte>>.Failed(transferResult.Message);
        }

        return OperationResult<Memory<byte>>.Ok(buffer.Slice(0, (int)transferResult.Value!));
    }

    public Task<OperationResult<uint>> ControlTransferAsync(
        byte requestType,
        byte request,
        ushort value,
        ushort index,
        Memory<byte> data,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
    {
        if (!IsOpen)
        {
            return Task.FromResult(OperationResult<uint>.Failed("Device not open."));
        }

        var setupPacket = new WinUsbApi.WINUSB_SETUP_PACKET
        {
            RequestType = requestType,
            Request = request,
            Value = value,
            Index = index,
            Length = (ushort)data.Length,
        };

        return Task.Run(
            () => ExecuteOverlappedControlTransfer(setupPacket, data.Pin(), (uint)data.Length, timeout, cancellationToken),
            cancellationToken);
    }

    private unsafe OperationResult<uint> ExecuteOverlappedPipe(
        byte pipeId,
        MemoryHandle pinnedBuffer,
        uint length,
        bool isRead,
        TimeSpan? timeout,
        CancellationToken cancellationToken)
    {
        using (pinnedBuffer)
        using (var waitEvent = new ManualResetEvent(false))
        {
            var overlapped = new WinUsbApi.OVERLAPPED
            {
                hEvent = waitEvent.SafeWaitHandle.DangerousGetHandle(),
            };

            var overlappedPtr = (nint)(&overlapped);
            var bufferPtr = (nint)pinnedBuffer.Pointer;

            var success = isRead
                ? WinUsbApi.WinUsb_ReadPipe(_handle, pipeId, bufferPtr, length, out var transferred, overlappedPtr)
                : WinUsbApi.WinUsb_WritePipe(_handle, pipeId, bufferPtr, length, out transferred, overlappedPtr);

            if (success == WinUsbApi.BOOL.TRUE)
            {
                return OperationResult<uint>.Ok(transferred);
            }

            var error = Marshal.GetLastWin32Error();
            if (error != WinUsbApi.WINUSB_ERROR_IO_PENDING)
            {
                var opName = isRead ? "ReadPipe" : "WritePipe";
                return error == WinUsbApi.WINUSB_ERROR_SEM_TIMEOUT
                    ? OperationResult<uint>.Failed($"{opName} timeout.")
                    : OperationResult<uint>.Failed($"{opName} failed with error {error}.");
            }

            return WaitOverlappedResult(waitEvent, overlappedPtr, pipeId, isRead ? "ReadPipe" : "WritePipe", timeout, cancellationToken);
        }
    }

    private unsafe OperationResult<uint> ExecuteOverlappedControlTransfer(
        WinUsbApi.WINUSB_SETUP_PACKET setupPacket,
        MemoryHandle pinnedBuffer,
        uint length,
        TimeSpan? timeout,
        CancellationToken cancellationToken)
    {
        using (pinnedBuffer)
        using (var waitEvent = new ManualResetEvent(false))
        {
            var overlapped = new WinUsbApi.OVERLAPPED
            {
                hEvent = waitEvent.SafeWaitHandle.DangerousGetHandle(),
            };

            var overlappedPtr = (nint)(&overlapped);
            var bufferPtr = (nint)pinnedBuffer.Pointer;

            var success = WinUsbApi.WinUsb_ControlTransfer(
                _handle,
                setupPacket,
                bufferPtr,
                length,
                out var transferred,
                overlappedPtr);

            if (success == WinUsbApi.BOOL.TRUE)
            {
                return OperationResult<uint>.Ok(transferred);
            }

            var error = Marshal.GetLastWin32Error();
            if (error != WinUsbApi.WINUSB_ERROR_IO_PENDING)
            {
                return OperationResult<uint>.Failed($"ControlTransfer failed with error {error}.");
            }

            return WaitOverlappedResult(waitEvent, overlappedPtr, pipeId: null, "ControlTransfer", timeout, cancellationToken);
        }
    }

    private OperationResult<uint> WaitOverlappedResult(
        ManualResetEvent waitEvent,
        nint overlappedPtr,
        byte? pipeId,
        string operationName,
        TimeSpan? timeout,
        CancellationToken cancellationToken)
    {
        var timeoutMs = timeout.HasValue ? (int)Math.Clamp(timeout.Value.TotalMilliseconds, 0, int.MaxValue) : Timeout.Infinite;
        var waitIndex = WaitHandle.WaitAny(new WaitHandle[] { waitEvent, cancellationToken.WaitHandle }, timeoutMs);

        if (waitIndex == 0)
        {
            if (WinUsbApi.WinUsb_GetOverlappedResult(_handle, overlappedPtr, out var transferred, WinUsbApi.BOOL.TRUE) == WinUsbApi.BOOL.TRUE)
            {
                return OperationResult<uint>.Ok(transferred);
            }

            var resultError = Marshal.GetLastWin32Error();
            return resultError == WinUsbApi.WINUSB_ERROR_SEM_TIMEOUT
                ? OperationResult<uint>.Failed($"{operationName} timeout.")
                : OperationResult<uint>.Failed($"{operationName} failed with error {resultError}.");
        }

        // Timed out or cancelled: abort the pipe so the kernel releases the OVERLAPPED and
        // the pinned buffer is safe to unpin when this method returns.
        if (pipeId.HasValue)
        {
            WinUsbApi.WinUsb_AbortPipe(_handle, pipeId.Value);
        }

        WinUsbApi.WinUsb_GetOverlappedResult(_handle, overlappedPtr, out _, WinUsbApi.BOOL.TRUE);

        return waitIndex == 1
            ? OperationResult<uint>.Failed($"{operationName} cancelled.")
            : OperationResult<uint>.Failed($"{operationName} timeout.");
    }

    private void CloseNative()
    {
        if (_handle != nint.Zero)
        {
            WinUsbApi.WinUsb_Free(_handle);
            _handle = nint.Zero;
        }

        _deviceHandle?.Dispose();
        _deviceHandle = null;
    }

    public void Dispose()
    {
        if (!_disposed)
        {
            CloseNative();
            _disposed = true;
        }
    }
}
