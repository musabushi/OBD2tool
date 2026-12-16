using AudiAI.Core.Abstractions;
using AudiAI.Core.ObdII;

namespace AudiAI.Communication.ObdII;

/// <summary>
/// Read-only battery voltage monitoring (Mode 01, PID 0x42 "control module voltage") over the
/// existing OBD-II/J2534 transport. It reuses <see cref="IOBDIIClient"/> and never opens a new
/// connection itself: when the client is not attached it only attaches to an already-open
/// session, and if none exists the result is <see cref="BatteryVoltageStatus.Disconnected"/>
/// without any vehicle traffic.
///
/// All reads are serialized through one gate, so this service never issues parallel requests
/// that could disturb other diagnostics on the same channel.
/// </summary>
public sealed class BatteryVoltageService
{
    private static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(5);

    private readonly IOBDIIClient _client;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public BatteryVoltageService(IOBDIIClient client) =>
        _client = ObdRequestBoundary.Ensure(client ?? throw new ArgumentNullException(nameof(client)));

    /// <summary>
    /// Reads the control module voltage once. Never returns a stale value: only a
    /// <see cref="BatteryVoltageStatus.Live"/> result carries <see cref="BatteryVoltageResult.Volts"/>.
    /// </summary>
    public async Task<BatteryVoltageResult> ReadAsync(
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!_client.IsOpen)
            {
                // Attach to an already-open session only (SessionObdIIClient never opens a
                // connection by itself); if there is none, report Disconnected without traffic.
                await _client.OpenAsync(cancellationToken).ConfigureAwait(false);
            }

            if (!_client.IsOpen)
            {
                return BatteryVoltageResult.Disconnected();
            }

            ObdIIResult result;
            try
            {
                result = await _client.SendRequestAsync(
                    new ObdIIRequest(ObdIIMode.ShowCurrentData, ObdIIProtocol.ControlModuleVoltagePid),
                    timeout ?? DefaultTimeout,
                    cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                return BatteryVoltageResult.Error($"Kommunikationsfel: {ex.Message}");
            }

            if (!result.Success || result.Response is null)
            {
                return IsNegativeResponse(result.Message)
                    ? BatteryVoltageResult.Unsupported(result.Message)
                    : BatteryVoltageResult.Error(result.Message);
            }

            try
            {
                var volts = ObdIIProtocol.DecodeControlModuleVoltage(result.Response);
                return BatteryVoltageResult.Live(volts);
            }
            catch (ObdIIProtocolException ex)
            {
                return BatteryVoltageResult.Error(ex.Message);
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    private static bool IsNegativeResponse(string message) =>
        message.Contains("negative response", StringComparison.OrdinalIgnoreCase);
}
