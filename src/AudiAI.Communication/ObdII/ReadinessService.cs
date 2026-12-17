using System;
using System.Threading;
using System.Threading.Tasks;
using AudiAI.Communication.ObdII;
using AudiAI.Core.Abstractions;
using AudiAI.Core.Models;
using AudiAI.Core.ObdII;
using Microsoft.Extensions.Logging;

namespace AudiAI.Communication.ObdII;

/// <summary>
/// Reads OBD-II Mode 01 PID 0x01 (readiness monitors + MIL + DTC count).
/// </summary>
public sealed class ReadinessService
{
    private readonly IOBDIIClient _client;
    private readonly ILogger<ReadinessService> _logger;

    private const int DefaultCanId = 0x7E0; // Engine ECU physical request ID

    public ReadinessService(IOBDIIClient client, ILogger<ReadinessService> logger)
    {
        _client = ObdRequestBoundary.Ensure(client ?? throw new ArgumentNullException(nameof(client)));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>
    /// Reads readiness monitors (Mode 01 PID 0x01) from the vehicle.
    /// </summary>
    /// <param name="canId">Physical CAN request ID (e.g., 0x7E0 for engine ECU).</param>
    /// <param name="timeout">Request timeout.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Parsed readiness result with monitors, MIL status, and DTC count.</param>
    public async Task<ReadinessResult> ReadReadinessAsync(
        int canId = DefaultCanId,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
    {
        var request = new ObdIIRequest(ObdIIMode.ShowCurrentData, 0x01);
        var timeoutValue = timeout ?? TimeSpan.FromSeconds(5);

        var result = await _client.SendRequestAsync(request, timeoutValue, cancellationToken).ConfigureAwait(false);

        if (!result.Success)
        {
            _logger.LogWarning("Readiness PID 0x01 misslyckades: {Message}", result.Message);
            return new ReadinessResult(Array.Empty<ReadinessMonitor>(), false, 0);
        }

        var response = result.Response;
        if (response is null)
        {
            _logger.LogWarning("Readiness PID 0x01 svarade utan data");
            return new ReadinessResult(Array.Empty<ReadinessMonitor>(), false, 0);
        }

        if (!response.EchoesMode(ObdIIMode.ShowCurrentData) || response.Pid != 0x01)
        {
            _logger.LogWarning("PID 0x01 svarade med felaktigt mode/PID: mode 0x{Mode:X2}, PID 0x{Pid:X2}", response.Mode, response.Pid);
            return new ReadinessResult(Array.Empty<ReadinessMonitor>(), false, 0);
        }

        try
        {
            var readiness = ReadinessParser.Parse(response.Data.ToArray());
            _logger.LogDebug("Readiness läst: MIL={MilOn}, DTC={Count}, Monitors={Count}", readiness.MilOn, readiness.DtcCount, readiness.Monitors.Count);
            return readiness;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Fel vid tolkning av PID 0x01 svar");
            return new ReadinessResult(Array.Empty<ReadinessMonitor>(), false, 0);
        }
    }
}