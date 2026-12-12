using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AudiAI.Communication.Bridge;
using AudiAI.Communication.Sessions;
using AudiAI.Communication.Usb;
using AudiAI.Core.Abstractions;
using AudiAI.Core.Models;
using AudiAI.Core.ObdII;

namespace AudiAI.Communication.Sessions;

/// <summary>
/// Manages one diagnostic session per discovered interface. J2534 and VAS sessions
/// are fully separate: a session is bound to exactly one interface and the two
/// technologies are never mixed in a single session.
/// </summary>
public sealed class DiagnosticSessionManager : IDiagnosticSessionManager
{
    private readonly IInterfaceDiscoveryService _discovery;
    private readonly string _j2534HostExePath;
    private readonly Func<string, string?, BridgeClient> _j2534ClientFactory;
    private readonly string _vasHost;
    private readonly int _vasPort;
    private readonly Dictionary<string, IDiagnosticSession> _sessions = new();

    public DiagnosticSessionManager(
        IInterfaceDiscoveryService discovery,
        string j2534HostExePath,
        Func<string, string?, BridgeClient> j2534ClientFactory,
        string vasHost = "192.168.13.69",
        int vasPort = 13400)
    {
        _discovery = discovery ?? throw new ArgumentNullException(nameof(discovery));
        _j2534HostExePath = j2534HostExePath ?? throw new ArgumentNullException(nameof(j2534HostExePath));
        _j2534ClientFactory = j2534ClientFactory ?? throw new ArgumentNullException(nameof(j2534ClientFactory));
        _vasHost = vasHost ?? throw new ArgumentNullException(nameof(vasHost));
        _vasPort = vasPort;
    }

    public Task<IReadOnlyList<DiagnosticInterfaceDescriptor>> GetAvailableInterfaces(
        CancellationToken ct = default) =>
        _discovery.DiscoverAsync(ct);

    public async Task<IDiagnosticSession> OpenSession(
        string interfaceId,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(interfaceId))
        {
            throw new ArgumentException("Interface id is required.", nameof(interfaceId));
        }

        // Return the existing session for this interface; never open twice.
        if (_sessions.TryGetValue(interfaceId, out var existing))
        {
            return existing;
        }

        // One interface at a time: the cables must never be mixed, and the UI presents a single
        // conscious choice. Opening a second interface is rejected instead of silently stacking.
        if (_sessions.Count > 0)
        {
            var activeInterfaceId = _sessions.Keys.First();
            throw new InvalidOperationException(
                $"A session is already open for interface '{activeInterfaceId}'. " +
                $"Close it before opening '{interfaceId}'.");
        }

        var interfaces = await GetAvailableInterfaces(ct);
        var descriptor = interfaces.FirstOrDefault(d => d.Id == interfaceId)
            ?? throw new KeyNotFoundException($"No interface with id '{interfaceId}' was discovered.");

        IDiagnosticSession session = descriptor.Technology switch
        {
            "J2534" => new J2534DiagnosticSession(
                _j2534ClientFactory(_j2534HostExePath, descriptor.LibraryPath)),
            "VAS 6154" => !string.IsNullOrEmpty(descriptor.UsbDevicePath)
                ? new Vas6154DiagnosticSession(descriptor.UsbDevicePath)
                : new Vas6154DiagnosticSession(_vasHost, _vasPort),
            _ => throw new NotSupportedException(
                $"Technology '{descriptor.Technology}' is not supported for interface '{interfaceId}'.")
        };

        OperationResult openResult;
        try
        {
            openResult = await session.OpenAsync(ct);
        }
        catch
        {
            await session.DisposeAsync().ConfigureAwait(false);
            throw;
        }

        if (!openResult.Success)
        {
            await session.DisposeAsync().ConfigureAwait(false);
            throw new InvalidOperationException(
                $"Failed to open session for interface '{interfaceId}': {openResult.Message}");
        }

        _sessions[interfaceId] = session;
        return session;
    }

    public async Task<IDiagnosticSession> OpenUsbSessionAsync(
        string interfaceId,
        string usbDevicePath,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(interfaceId))
        {
            throw new ArgumentException("Interface id is required.", nameof(interfaceId));
        }

        if (string.IsNullOrWhiteSpace(usbDevicePath))
        {
            throw new ArgumentException("USB device path is required.", nameof(usbDevicePath));
        }

        // Return the existing session for this interface; never open twice.
        if (_sessions.TryGetValue(interfaceId, out var existing))
        {
            return existing;
        }

        // One interface at a time: the cables must never be mixed, and the UI presents a single
        // conscious choice. Opening a second interface is rejected instead of silently stacking.
        if (_sessions.Count > 0)
        {
            var activeInterfaceId = _sessions.Keys.First();
            throw new InvalidOperationException(
                $"A session is already open for interface '{activeInterfaceId}'. " +
                $"Close it before opening '{interfaceId}'.");
        }

        var interfaces = await GetAvailableInterfaces(ct);
        var descriptor = interfaces.FirstOrDefault(d => d.Id == interfaceId)
            ?? throw new KeyNotFoundException($"No interface with id '{interfaceId}' was discovered.");

        if (descriptor.Technology != "VAS 6154")
        {
            throw new NotSupportedException(
                $"USB sessions are only supported for VAS 6154, not '{descriptor.Technology}'.");
        }

        var session = new Vas6154DiagnosticSession(usbDevicePath);
        var openResult = await session.OpenUsbAsync(ct).ConfigureAwait(false);

        if (!openResult.Success)
        {
            await session.DisposeAsync().ConfigureAwait(false);
            throw new InvalidOperationException(
                $"Failed to open USB session for interface '{interfaceId}': {openResult.Message}");
        }

        _sessions[interfaceId] = session;
        return session;
    }

    public async Task CloseSession(string interfaceId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(interfaceId))
        {
            throw new ArgumentException("Interface id is required.", nameof(interfaceId));
        }

        if (_sessions.TryGetValue(interfaceId, out var session))
        {
            try
            {
                await session.CloseAsync(ct).ConfigureAwait(false);
            }
            finally
            {
                await session.DisposeAsync().ConfigureAwait(false);
                _sessions.Remove(interfaceId);
            }
        }
    }

    public async Task<bool> TryGetSessionIsOpen(
        string interfaceId,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(interfaceId))
        {
            return false;
        }

        if (!_sessions.TryGetValue(interfaceId, out var session))
        {
            return false;
        }

        // J2534: bridge process may have exited. VAS: TCP peer may have dropped.
        return session.IsOpen;
    }

    public async Task<ObdIIResult> SendObdRequestAsync(
        string interfaceId,
        ObdIIRequest request,
        TimeSpan? timeout = null,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(interfaceId))
        {
            throw new ArgumentException("Interface id is required.", nameof(interfaceId));
        }

        if (!_sessions.TryGetValue(interfaceId, out var session))
        {
            throw new KeyNotFoundException($"No open session for interface '{interfaceId}'.");
        }

        return await session.SendObdRequestAsync(request, timeout, ct).ConfigureAwait(false);
    }

    public async Task<UdsResult> SendUdsRequestAsync(
        string interfaceId,
        int canId,
        byte[] payload,
        TimeSpan? timeout = null,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(interfaceId))
        {
            throw new ArgumentException("Interface id is required.", nameof(interfaceId));
        }

        if (!_sessions.TryGetValue(interfaceId, out var session))
        {
            return UdsResult.Failed($"No open session for interface '{interfaceId}'.");
        }

        return await session.SendUdsRequestAsync(canId, payload, timeout, ct).ConfigureAwait(false);
    }

    public async Task<int?> TryReadBatteryMillivoltsAsync(
        string interfaceId,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(interfaceId))
        {
            return null;
        }

        if (!_sessions.TryGetValue(interfaceId, out var session) || !session.IsOpen)
        {
            return null;
        }

        return await session.ReadBatteryMillivoltsAsync(ct).ConfigureAwait(false);
    }
}
