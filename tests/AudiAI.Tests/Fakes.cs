using AudiAI.Communication.J2534;
using AudiAI.Communication.Vas;
using AudiAI.Core.Abstractions;
using AudiAI.Core.Models;

namespace AudiAI.Tests;

internal sealed class FakeJ2534Registry : IJ2534Registry
{
    private readonly List<RawJ2534Registration> _registrations;

    public FakeJ2534Registry(params RawJ2534Registration[] registrations) =>
        _registrations = [.. registrations];

    public IReadOnlyList<RawJ2534Registration> ReadRegistrations() => _registrations;
}

internal sealed class FakeFileProbe : IFileProbe
{
    private readonly HashSet<string> _existing;

    public FakeFileProbe(params string[] existing) =>
        _existing = new HashSet<string>(existing, StringComparer.OrdinalIgnoreCase);

    public bool Exists(string path) => _existing.Contains(path);
}

internal sealed class FakeBitnessProbe : IPeBitnessProbe
{
    private readonly Dictionary<string, TransportBitness> _map;

    public FakeBitnessProbe(params (string Path, TransportBitness Bitness)[] entries) =>
        _map = entries.ToDictionary(e => e.Path, e => e.Bitness, StringComparer.OrdinalIgnoreCase);

    public TransportBitness Read(string path) =>
        _map.TryGetValue(path, out var bitness) ? bitness : TransportBitness.Unknown;
}

internal sealed class FakePnpEnumerator : IPnpDeviceEnumerator
{
    private readonly List<PnpDevice> _devices;

    public FakePnpEnumerator(params PnpDevice[] devices) => _devices = [.. devices];

    public IReadOnlyList<PnpDevice> GetDevices() => _devices;
}

internal sealed class FakeDiscoveryService : IInterfaceDiscoveryService
{
    private readonly IReadOnlyList<DiagnosticInterfaceDescriptor> _descriptors;

    public FakeDiscoveryService(params DiagnosticInterfaceDescriptor[] descriptors) =>
        _descriptors = descriptors;

    public Task<IReadOnlyList<DiagnosticInterfaceDescriptor>> DiscoverAsync(
        CancellationToken cancellationToken = default) =>
        Task.FromResult(_descriptors);
}
