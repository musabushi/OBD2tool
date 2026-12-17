using System.Collections.Generic;
using System.Threading.Tasks;
using AudiAI.AI;
using AudiAI.Communication.J2534;
using AudiAI.Communication.Sessions;
using AudiAI.Communication.Uds;
using AudiAI.Communication.Vas;
using AudiAI.Core.Abstractions;
using AudiAI.Core.Models;
using AudiAI.Core.ObdII;
using AudiAI.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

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

/// <summary>A session manager with no open session and no traffic; used where sessions are irrelevant.</summary>
internal sealed class FakeDiagnosticSessionManager : IDiagnosticSessionManager
{
    public bool SessionOpen { get; set; }

    public Task<IReadOnlyList<DiagnosticInterfaceDescriptor>> GetAvailableInterfaces(
        CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<DiagnosticInterfaceDescriptor>>([]);

    public Task<IDiagnosticSession> OpenSession(string interfaceId, CancellationToken ct = default) =>
        throw new NotSupportedException();

    public Task<IDiagnosticSession> OpenUsbSessionAsync(string interfaceId, string usbDevicePath, CancellationToken ct = default) =>
        throw new NotSupportedException();

    public Task CloseSession(string interfaceId, CancellationToken ct = default) =>
        Task.CompletedTask;

    public Task<bool> TryGetSessionIsOpen(string interfaceId, CancellationToken ct = default) =>
        Task.FromResult(SessionOpen);

    public Task<ObdIIResult> SendObdRequestAsync(
        string interfaceId,
        ObdIIRequest request,
        TimeSpan? timeout = null,
        CancellationToken ct = default) =>
        Task.FromResult(ObdIIResult.Failed("not used"));

    public Task<UdsResult> SendUdsRequestAsync(
        string interfaceId,
        int canId,
        byte[] payload,
        TimeSpan? timeout = null,
        CancellationToken ct = default) =>
        Task.FromResult(UdsResult.Failed("not used"));

    public Task<int?> TryReadBatteryMillivoltsAsync(string interfaceId, CancellationToken ct = default) =>
        Task.FromResult<int?>(null);
}

internal sealed class FakeSnapshotService : IDiagnosticSnapshotService
{
    public bool IsOpen { get; set; }
    public int CaptureCalls { get; private set; }
    public SnapshotResult Result { get; set; } =
        new(ReadingStatus.Disconnected, null, "Ingen öppen session.");

    public Task AttachAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task<SnapshotResult> CaptureAsync(
        VehicleProfile vehicle,
        IReadOnlyList<SensorDefinition> sensors,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
    {
        CaptureCalls++;
        return Task.FromResult(Result);
    }
}

internal sealed class FakeMechanicService : IAiMechanicService
{
    public AiMechanicRequest? LastRequest { get; private set; }
    public AiMechanicResult Result { get; set; } = new(true, "Test");

    public Task<AiMechanicResult> AnalyzeAsync(
        AiMechanicRequest request, CancellationToken cancellationToken = default)
    {
        LastRequest = request;
        return Task.FromResult(Result);
    }
}

internal sealed class FakeRefiner : IAiMechanicRefiner
{
    public bool IsConfigured { get; set; } = true;
    public AiMechanicRequest? LastRequest { get; private set; }
    public AiMechanicResult? Result { get; set; }

    public Task<AiMechanicResult?> RefineAsync(
        AiMechanicRequest request,
        AiMechanicResult baseline,
        CancellationToken cancellationToken = default)
    {
        LastRequest = request;
        return Task.FromResult(Result);
    }
}

internal sealed class FakeDbContextFactory : IDbContextFactory<AudiAiDbContext>
{
    public AudiAiDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<AudiAiDbContext>()
            .UseInMemoryDatabase("FakeReportsDb")
            .Options;
        return new AudiAiDbContext(options);
    }
}

/// <summary>Fake UdsService for testing vehicle identification.</summary>
internal sealed class FakeUdsService : IAutoScanUdsService
{
    public ReadResult<string>? VinResult { get; set; }
    public UdsReadContext? ReadContext { get; set; }
    public bool AttachCalled { get; private set; }
    public bool FindReadContextCalled { get; private set; }

    public Task<UdsReadContext?> FindReadContextAsync(CancellationToken cancellationToken = default)
    {
        FindReadContextCalled = true;
        return Task.FromResult(ReadContext);
    }

    public Task<ReadResult<string>> ReadVinUdsAsync(int canId = UdsService.EngineCanId, TimeSpan? timeout = null, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(VinResult ?? ReadResult<string>.Error("not configured"));
    }

    public Task<ReadResult<string>> ReadVinUdsAsync(UdsReadContext context, TimeSpan? timeout = null, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(VinResult ?? ReadResult<string>.Error("not configured"));
    }

    public Task<ReadResult<IReadOnlyList<DtcRecord>>> ReadDtcsUdsAsync(byte mask = 0xFF, int canId = UdsService.EngineCanId, TimeSpan? timeout = null, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(ReadResult<IReadOnlyList<DtcRecord>>.Live(Array.Empty<DtcRecord>()));
    }

    public Task<ReadResult<string>> ReadDidAsync(ushort did, int canId = UdsService.EngineCanId, TimeSpan? timeout = null, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(ReadResult<string>.Error("not configured"));
    }

    public Task AttachAsync(CancellationToken cancellationToken = default)
    {
        AttachCalled = true;
        return Task.CompletedTask;
    }

    public bool IsOpen => true;
}

/// <summary>Fake OBD-II client for testing fallback VIN reading.</summary>
internal sealed class FakeObdIIClient : IOBDIIClient
{
    public bool IsOpen { get; set; }
    public ObdIIResult? VinResult { get; set; }
    public ObdIIRequest? LastRequest { get; private set; }

    public Task OpenAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task CloseAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task<ObdIIResult> SendRequestAsync(ObdIIRequest request, TimeSpan? timeout = null, CancellationToken cancellationToken = default)
    {
        LastRequest = request;
        return Task.FromResult(VinResult ?? ObdIIResult.Failed("not configured"));
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
