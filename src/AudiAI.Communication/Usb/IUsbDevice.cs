using System;
using System.Threading;
using System.Threading.Tasks;
using AudiAI.Core.Abstractions;

namespace AudiAI.Communication.Usb;

/// <summary>
/// Interface for USB device communication. Abstracts the underlying transport (WinUSB, libusb, etc.).
/// </summary>
public interface IUsbDevice : IDisposable
{
    /// <summary>True when the device is open and ready for communication.</summary>
    bool IsOpen { get; }

    /// <summary>Opens the USB device for communication.</summary>
    /// <param name="devicePath">WinUSB device path (e.g., "\\?\usb#vid_103a&pid_6154#{...}").</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task<OperationResult> OpenAsync(string devicePath, CancellationToken cancellationToken = default);

    /// <summary>Closes the USB device.</summary>
    Task<OperationResult> CloseAsync(CancellationToken cancellationToken = default);

    /// <summary>Writes data to a bulk OUT pipe.</summary>
    /// <param name="pipeId">Pipe ID (endpoint address).</param>
    /// <param name="data">Data to write.</param>
    /// <param name="timeout">Write timeout.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task<OperationResult<uint>> WritePipeAsync(byte pipeId, ReadOnlyMemory<byte> data, TimeSpan? timeout = null, CancellationToken cancellationToken = default);

    /// <summary>Reads data from a bulk IN pipe.</summary>
    /// <param name="pipeId">Pipe ID (endpoint address).</param>
    /// <param name="buffer">Buffer to read into.</param>
    /// <param name="timeout">Read timeout.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task<OperationResult<Memory<byte>>> ReadPipeAsync(byte pipeId, Memory<byte> buffer, TimeSpan? timeout = null, CancellationToken cancellationToken = default);

    /// <summary>Performs a control transfer on endpoint 0.</summary>
    /// <param name="requestType">bmRequestType.</param>
    /// <param name="request">bRequest.</param>
    /// <param name="value">wValue.</param>
    /// <param name="index">wIndex.</param>
    /// <param name="data">Data buffer (for OUT transfers) or buffer to fill (for IN transfers).</param>
    /// <param name="timeout">Transfer timeout.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task<OperationResult<uint>> ControlTransferAsync(
        byte requestType,
        byte request,
        ushort value,
        ushort index,
        Memory<byte> data,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default);

    /// <summary>Gets the bulk IN pipe ID (for reading).</summary>
    byte? BulkInPipeId { get; }

    /// <summary>Gets the bulk OUT pipe ID (for writing).</summary>
    byte? BulkOutPipeId { get; }

    /// <summary>Gets the interrupt IN pipe ID (for notifications).</summary>
    byte? InterruptInPipeId { get; }
}