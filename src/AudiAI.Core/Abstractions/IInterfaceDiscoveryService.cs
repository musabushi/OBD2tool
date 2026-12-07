using AudiAI.Core.Models;

namespace AudiAI.Core.Abstractions;

/// <summary>Read-only discovery of locally installed diagnostic interfaces.</summary>
public interface IInterfaceDiscoveryService
{
    Task<IReadOnlyList<DiagnosticInterfaceDescriptor>> DiscoverAsync(
        CancellationToken cancellationToken = default);
}
