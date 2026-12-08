using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AudiAI.Communication.Bridge;
using AudiAI.Communication.Sessions;
using AudiAI.Core.Abstractions;
using AudiAI.Core.Models;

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
    private readonly Func<string, BridgeClient> _j2534ClientFactory;
    private readonly string _vasHost;
    private readonly int _vasPort;
    private readonly Dictionary<string, IDiagnosticSession> _sessions = new();

    public DiagnosticSessionManager(
        IInterfaceDiscoveryService discovery,
        string j2534HostExePath,
        Func<string, BridgeClient> j2534ClientFactory,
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

        var interfaces = await GetAvailableInterfaces(ct);
        var descriptor = interfaces.FirstOrDefault(d => d.Id == interfaceId)
            ?? throw new KeyNotFoundException($"No interface with id '{interfaceId}' was discovered.");

        IDiagnosticSession session = descriptor.Technology switch
        {
            "J2534" => new J2534DiagnosticSession(_j2534ClientFactory(_j2534HostExePath)),
            "VAS 6154" => new Vas6154DiagnosticSession(_vasHost, _vasPort),
            _ => throw new NotSupportedException(
                $"Technology '{descriptor.Technology}' is not supported for interface '{interfaceId}'.")
        };

        var openResult = await session.OpenAsync(ct);
        if (!openResult.Success)
        {
            throw new InvalidOperationException(
                $"Failed to open session for interface '{interfaceId}': {openResult.Message}");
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
            _sessions.Remove(interfaceId);
            await session.CloseAsync(ct).ConfigureAwait(false);
            await session.DisposeAsync().ConfigureAwait(false);
        }
    }
}
