using AudiAI.Communication.Elm327;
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
    private readonly Elm327AdapterDetector _elm327Detector;

    public InterfaceDiscoveryService(J2534RegistrationScanner j2534Scanner, Vas6154Detector vasDetector, Elm327AdapterDetector elm327Detector)
    {
        _j2534Scanner = j2534Scanner;
        _vasDetector = vasDetector;
        _elm327Detector = elm327Detector;
    }

    public Task<IReadOnlyList<DiagnosticInterfaceDescriptor>> DiscoverAsync(
        CancellationToken cancellationToken = default)
    {
        return Task.Run<IReadOnlyList<DiagnosticInterfaceDescriptor>>(
            async () =>
            {
                var descriptors = new List<DiagnosticInterfaceDescriptor>();
                descriptors.AddRange(_j2534Scanner.Scan());
                descriptors.Add(_vasDetector.Detect());
                descriptors.AddRange(await _elm327Detector.DiscoverAsync());
                return descriptors;
            },
            cancellationToken);
    }
}
