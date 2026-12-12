using System.Threading;
using System.Threading.Tasks;
using AudiAI.Core.Models;

namespace AudiAI.Communication.Uds;

/// <summary>
/// Minimal interface for UDS operations needed by <see cref="AutoScanService"/> and <see cref="EcuIdentificationService"/>.
/// Allows test fakes without depending on the sealed <see cref="UdsService"/>.
/// </summary>
public interface IAutoScanUdsService
{
    /// <summary>Attaches to an open diagnostic session.</summary>
    Task AttachAsync(CancellationToken cancellationToken = default);

    /// <summary>True when a session is attached.</summary>
    bool IsOpen { get; }

    /// <summary>Reads VIN via UDS 0x22 0xF190.</summary>
    Task<ReadResult<string>> ReadVinUdsAsync(
        int canId = UdsService.EngineCanId,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default);

    /// <summary>Reads DTCs via UDS 0x19 0x02.</summary>
    Task<ReadResult<IReadOnlyList<DtcRecord>>> ReadDtcsUdsAsync(
        byte mask = 0xFF,
        int canId = UdsService.EngineCanId,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default);

    /// <summary>Reads a single Data Identifier (DID) via UDS 0x22.</summary>
    Task<ReadResult<string>> ReadDidAsync(
        ushort did,
        int canId = UdsService.EngineCanId,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default);
}