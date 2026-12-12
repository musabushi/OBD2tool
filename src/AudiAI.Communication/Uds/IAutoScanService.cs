using System.Threading;
using System.Threading.Tasks;
using AudiAI.Core.Models;

namespace AudiAI.Communication.Uds;

/// <summary>
/// Orchestrates a full Auto-Scan: iterates all known ECUs, reads VIN + DTCs per ECU,
/// and generates a VCDS-format report saved to disk.
/// </summary>
public interface IAutoScanService
{
    /// <summary>
    /// Runs the Auto-Scan. Returns when all ECUs have been processed or the session closes.
    /// </summary>
    /// <param name="cancellationToken">Token to cancel the scan.</param>
    /// <returns>Complete scan result including per-ECU data and report file path.</returns>
    Task<AutoScanResult> RunAsync(CancellationToken cancellationToken = default);
}