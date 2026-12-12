using System;
using System.Threading;
using System.Threading.Tasks;
using AudiAI.Communication.Uds;
using AudiAI.Core.Models;
using AudiAI.Core.Uds;
using Microsoft.Extensions.Logging;

namespace AudiAI.Communication.Uds;

/// <summary>
/// Reads ECU identification data via UDS 0x22 ReadDataByIdentifier (DIDs F190-F199).
/// </summary>
public sealed class EcuIdentificationService
{
    private readonly IAutoScanUdsService _uds;
    private readonly ILogger<EcuIdentificationService> _logger;

    // Standard DIDs per ISO 14229-1 / ISO 15031-5
    private static readonly (ushort Did, string FieldName)[] StandardDids =
    [
        (0xF190, nameof(EcuIdentification.Vin)),
        (0xF191, nameof(EcuIdentification.Manufacturer)),
        (0xF192, nameof(EcuIdentification.EcuSwVersion)),
        (0xF193, nameof(EcuIdentification.SystemName)),
        (0xF194, nameof(EcuIdentification.SystemSupplier)),
        (0xF195, nameof(EcuIdentification.EcuHwVersion)),
        (0xF196, nameof(EcuIdentification.EcuSwVersionDetailed)),
        (0xF197, nameof(EcuIdentification.EcuSerial)),
        (0xF198, nameof(EcuIdentification.EcuSwDate)),
        (0xF199, nameof(EcuIdentification.EcuHwDate)),
    ];

    public EcuIdentificationService(IAutoScanUdsService uds, ILogger<EcuIdentificationService> logger)
    {
        _uds = uds ?? throw new ArgumentNullException(nameof(uds));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>
    /// Reads ECU identification data (DIDs F190-F199) from the specified ECU.
    /// </summary>
    /// <param name="canId">Physical CAN request ID (e.g., 0x7E0 for engine ECU).</param>
    /// <param name="timeout">Request timeout per DID.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>ECU identification data with all supported DIDs.</returns>
    public async Task<EcuIdentification> ReadEcuIdentificationAsync(
        int canId = UdsService.EngineCanId,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
    {
        var results = new Dictionary<string, string>();

        foreach (var (did, fieldName) in StandardDids)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                var result = await _uds.ReadDidAsync(did, canId, timeout, cancellationToken).ConfigureAwait(false);

                if (result.Status == ReadingStatus.Live)
                {
                    results[fieldName] = result.Value ?? "Stöds ej";
                }
                else if (result.Status == ReadingStatus.Unsupported)
                {
                    results[fieldName] = "Stöds ej";
                }
                else if (result.Status == ReadingStatus.Error)
                {
                    results[fieldName] = result.Message ?? "Fel";
                }
                else
                {
                    results[fieldName] = "Fel";
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Fel vid läsning av DID 0x{Did:X4}", did);
                results[fieldName] = "Fel";
            }
        }

        return new EcuIdentification(
            Vin: results.GetValueOrDefault(nameof(EcuIdentification.Vin), ""),
            Manufacturer: results.GetValueOrDefault(nameof(EcuIdentification.Manufacturer), ""),
            EcuSwVersion: results.GetValueOrDefault(nameof(EcuIdentification.EcuSwVersion), ""),
            SystemName: results.GetValueOrDefault(nameof(EcuIdentification.SystemName), ""),
            SystemSupplier: results.GetValueOrDefault(nameof(EcuIdentification.SystemSupplier), ""),
            EcuHwVersion: results.GetValueOrDefault(nameof(EcuIdentification.EcuHwVersion), ""),
            EcuSwVersionDetailed: results.GetValueOrDefault(nameof(EcuIdentification.EcuSwVersionDetailed), ""),
            EcuSerial: results.GetValueOrDefault(nameof(EcuIdentification.EcuSerial), ""),
            EcuSwDate: results.GetValueOrDefault(nameof(EcuIdentification.EcuSwDate), ""),
            EcuHwDate: results.GetValueOrDefault(nameof(EcuIdentification.EcuHwDate), "")
        );
    }
}