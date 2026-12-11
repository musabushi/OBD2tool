using AudiAI.Core.Abstractions;
using AudiAI.Core.Models;

namespace AudiAI.Communication.ObdII;

/// <summary>
/// Captures a fresh read-only diagnostic snapshot through <see cref="LiveDataService"/>, so every
/// read uses the same serialized gate as the rest of the app. It never opens a connection on its
/// own: without an open session it returns <see cref="ReadingStatus.Disconnected"/> and sends
/// nothing.
/// </summary>
public sealed class DiagnosticSnapshotService : IDiagnosticSnapshotService
{
    private readonly LiveDataService _liveData;

    public DiagnosticSnapshotService(LiveDataService liveData) =>
        _liveData = liveData ?? throw new ArgumentNullException(nameof(liveData));

    public bool IsOpen => _liveData.IsOpen;

    public Task AttachAsync(CancellationToken cancellationToken = default) =>
        _liveData.AttachAsync(cancellationToken);

    public async Task<SnapshotResult> CaptureAsync(
        VehicleProfile vehicle,
        IReadOnlyList<SensorDefinition> sensors,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(vehicle);
        ArgumentNullException.ThrowIfNull(sensors);

        if (!_liveData.IsOpen)
        {
            return new SnapshotResult(ReadingStatus.Disconnected, null, "Ingen öppen session.");
        }

        var vinResult = await _liveData.ReadVinAsync(timeout, cancellationToken).ConfigureAwait(false);
        var vin = vinResult.Status == ReadingStatus.Live ? vinResult.Value : null;

        var dtcs = new List<DtcRecord>();

        var confirmed = await _liveData.ReadConfirmedDtcsAsync(timeout, cancellationToken).ConfigureAwait(false);
        if (confirmed.Status == ReadingStatus.Disconnected)
        {
            return DisconnectedDuringRead();
        }

        if (confirmed.Status == ReadingStatus.Live && confirmed.Value is not null)
        {
            dtcs.AddRange(confirmed.Value);
        }

        var pending = await _liveData.ReadPendingDtcsAsync(timeout, cancellationToken).ConfigureAwait(false);
        if (pending.Status == ReadingStatus.Disconnected)
        {
            return DisconnectedDuringRead();
        }

        if (pending.Status == ReadingStatus.Live && pending.Value is not null)
        {
            dtcs.AddRange(pending.Value);
        }

        var readings = await _liveData.ReadSensorsAsync(sensors, timeout, cancellationToken).ConfigureAwait(false);
        if (!_liveData.IsOpen)
        {
            return DisconnectedDuringRead();
        }

        var liveData = readings
            .Where(reading => reading.Status == ReadingStatus.Live && reading.Value.HasValue)
            .Select(reading => new SensorReading
            {
                Key = reading.Key,
                Value = reading.Value!.Value,
                Unit = reading.Unit,
                RecordedUtc = reading.ReadAtUtc
            })
            .ToList();

        var snapshot = new DiagnosticSnapshot(
            vehicle,
            vin,
            dtcs,
            liveData,
            DateTimeOffset.UtcNow);

        var anyLive = vin is not null
            || confirmed.Status == ReadingStatus.Live
            || pending.Status == ReadingStatus.Live
            || liveData.Count > 0;

        var status = anyLive ? ReadingStatus.Live : ReadingStatus.Error;
        var message = $"{dtcs.Count} felkod(er), {liveData.Count} livevärde(n).";

        return new SnapshotResult(status, snapshot, message);
    }

    private static SnapshotResult DisconnectedDuringRead() =>
        new(ReadingStatus.Disconnected, null, "Sessionen försvann under läsningen. Ingen data visas.");
}
