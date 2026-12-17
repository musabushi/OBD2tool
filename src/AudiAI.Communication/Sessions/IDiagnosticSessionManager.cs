using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using AudiAI.Core.Abstractions;
using AudiAI.Core.Models;
using AudiAI.Core.ObdII;

namespace AudiAI.Communication.Sessions;

/// <summary>
/// Manages one diagnostic session per discovered interface. J2534 and VAS sessions
/// are never mixed: each session is bound to exactly one interface.
/// </summary>
public interface IDiagnosticSessionManager
{
    /// <summary>Lists the interfaces currently discovered.</summary>
    Task<IReadOnlyList<DiagnosticInterfaceDescriptor>> GetAvailableInterfaces(
        CancellationToken ct = default);

    /// <summary>Opens (and returns) the session bound to <paramref name="interfaceId"/>.</summary>
    Task<IDiagnosticSession> OpenSession(
        string interfaceId,
        CancellationToken ct = default);

    /// <summary>Opens the qualified VW OS TP2.0 channel on an explicitly selected VAS USB interface.</summary>
    Task<IKwpIdentificationSession> OpenQualifiedTp20Session(string interfaceId, CancellationToken ct = default) =>
        Task.FromException<IKwpIdentificationSession>(new NotSupportedException("VW TP 2.0 saknas."));

    /// <summary>Opens a USB session for VAS 6154 using a specific device path.</summary>
    Task<IDiagnosticSession> OpenUsbSessionAsync(
        string interfaceId,
        string usbDevicePath,
        CancellationToken ct = default);

    /// <summary>Closes and disposes the session bound to <paramref name="interfaceId"/>.</summary>
    Task CloseSession(
        string interfaceId,
        CancellationToken ct = default);

    /// <summary>Closes this session only if it still owns the interface.</summary>
    Task CloseSessionIfCurrentAsync(string interfaceId, IDiagnosticSession expected, CancellationToken ct = default) =>
        Task.FromException(new NotSupportedException("Villkorad sessionsstängning saknas."));

    /// <summary>
    /// Returns true if a session is bound to <paramref name="interfaceId"/> and its
    /// transport is still alive. False if no session exists or the transport died.
    /// </summary>
    Task<bool> TryGetSessionIsOpen(
        string interfaceId,
        CancellationToken ct = default);

    /// <summary>Returns the current open instance without opening hardware or sending traffic.</summary>
    IDiagnosticSession? TryGetOpenSession(string interfaceId) => null;

    /// <summary>Sends an OBD-II request over the session bound to <paramref name="interfaceId"/>.</summary>
    Task<ObdIIResult> SendObdRequestAsync(
        string interfaceId,
        ObdIIRequest request,
        TimeSpan? timeout = null,
        CancellationToken ct = default);

    /// <summary>
    /// Sends a read-only UDS request over the session bound to <paramref name="interfaceId"/>.
    /// Unknown interface → a failed <see cref="UdsResult"/> (nothing is sent).
    /// </summary>
    Task<UdsResult> SendUdsRequestAsync(
        string interfaceId,
        int canId,
        byte[] payload,
        TimeSpan? timeout = null,
        CancellationToken ct = default);

    /// <summary>
    /// Read-only battery voltage (READ_VBATT) over the session bound to
    /// <paramref name="interfaceId"/>, in millivolts. Null when no session is open or the
    /// technology cannot report it. Never sends anything to the vehicle.
    /// </summary>
    Task<int?> TryReadBatteryMillivoltsAsync(
        string interfaceId,
        CancellationToken ct = default);
}
