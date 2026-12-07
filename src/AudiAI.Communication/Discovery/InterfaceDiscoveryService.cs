using AudiAI.Communication.J2534;
using AudiAI.Communication.Vas;
using AudiAI.Core.Abstractions;
using AudiAI.Core.Models;

namespace AudiAI.Communication.Discovery;

/// <summary>
/// Aggregates read-only interface discovery into one list for the user interface.
/// Runs off the UI thread because registry and WMI queries can be slow.
/// </summary>
public sealed class InterfaceDiscoveryService : IInterfaceDiscoveryService
{
    private readonly J2534RegistrationScanner _j2534Scanner;
    private readonly Vas6154Detector _vasDetector;

    public InterfaceDiscoveryService(J2534RegistrationScanner j2534Scanner, Vas6154Detector vasDetector)
    {
        _j2534Scanner = j2534Scanner;
        _vasDetector = vasDetector;
    }

    public Task<IReadOnlyList<DiagnosticInterfaceDescriptor>> DiscoverAsync(
        CancellationToken cancellationToken = default)
    {
        return Task.Run<IReadOnlyList<DiagnosticInterfaceDescriptor>>(
            () =>
            {
                var descriptors = new List<DiagnosticInterfaceDescriptor>();
                descriptors.AddRange(_j2534Scanner.Scan());
                descriptors.Add(_vasDetector.Detect());
                return descriptors;
            },
            cancellationToken);
    }
}
