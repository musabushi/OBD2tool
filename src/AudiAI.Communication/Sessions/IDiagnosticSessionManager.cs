using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using AudiAI.Core.Abstractions;
using AudiAI.Core.Models;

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

    /// <summary>Closes and disposes the session bound to <paramref name="interfaceId"/>.</summary>
    Task CloseSession(
        string interfaceId,
        CancellationToken ct = default);
}
