using System.Threading;
using System.Threading.Tasks;
using AudiAI.Core.Models;

namespace AudiAI.Communication.Uds;

/// <summary>
/// Reads VIN and DTCs over a documented route in an already open diagnostic session.
/// </summary>
public interface IAutoScanService
{
    Task<UdsReadContext?> FindReadContextAsync(CancellationToken cancellationToken = default);

    Task<AutoScanResult> RunAsync(UdsReadContext context, CancellationToken cancellationToken = default);
}
