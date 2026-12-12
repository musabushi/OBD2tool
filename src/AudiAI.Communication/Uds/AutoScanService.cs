using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AudiAI.Communication.Sessions;
using AudiAI.Core.Models;
using AudiAI.Vehicle;
using Microsoft.Extensions.Logging;

namespace AudiAI.Communication.Uds;

/// <summary>
/// Orchestrates a full Auto-Scan: iterates all known ECUs, reads VIN + DTCs per ECU,
/// and generates a VCDS-format report saved to disk.
/// </summary>
public sealed class AutoScanService : IAutoScanService
{
    private const int EcuTimeoutSeconds = 3;
    private static readonly TimeSpan EcuTimeout = TimeSpan.FromSeconds(EcuTimeoutSeconds);

    private readonly IAutoScanUdsService _uds;
    private readonly IDiagnosticSessionManager _sessionManager;
    private readonly ILogger<AutoScanService> _logger;

    public AutoScanService(
        IAutoScanUdsService uds,
        IDiagnosticSessionManager sessionManager,
        ILogger<AutoScanService> logger)
    {
        _uds = uds ?? throw new ArgumentNullException(nameof(uds));
        _sessionManager = sessionManager ?? throw new ArgumentNullException(nameof(sessionManager));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<AutoScanResult> RunAsync(CancellationToken cancellationToken = default)
    {
        var startedAt = DateTimeOffset.Now;
        var results = new List<AutoScanEcuResult>();

        // Ensure we're attached to a session
        await _uds.AttachAsync(cancellationToken).ConfigureAwait(false);
        if (!_uds.IsOpen)
        {
            _logger.LogWarning("Auto-Scan avbruten: ingen öppen session");
            return CreateResult(results, startedAt, string.Empty);
        }

        var ecus = UdsCatalogue.Ecus;
        for (var index = 0; index < ecus.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            // Check session still alive before each ECU
            var sessionStillOpen = await _sessionManager.TryGetSessionIsOpen("vas6154", cancellationToken).ConfigureAwait(false);
            if (!sessionStillOpen)
            {
                _logger.LogWarning("Session stängdes under Auto-Scan vid ECU index {Index}", index);
                results.AddRange(CreateSkippedResults(ecus, index));
                break;
            }

            var ecu = ecus[index];
            var canId = (uint)ecu.CanId;
            var name = ecu.Name;

            _logger.LogDebug("Auto-Scan: skannar {Name} (0x{CanId:X3})", name, canId);

            // Read VIN with timeout
            var vinResult = await ReadWithTimeout(
                () => _uds.ReadVinUdsAsync((int)canId, EcuTimeout, cancellationToken),
                "VIN",
                canId,
                cancellationToken).ConfigureAwait(false);

            // Read DTCs with timeout
            var dtcResult = await ReadWithTimeout(
                () => _uds.ReadDtcsUdsAsync(0xFF, (int)canId, EcuTimeout, cancellationToken),
                "DTC",
                canId,
                cancellationToken).ConfigureAwait(false);

            var (status, note) = DetermineStatus(vinResult, dtcResult);
            var vin = vinResult.Status == ReadingStatus.Live ? vinResult.Value ?? "" : "";
            var dtcCount = dtcResult.Status == ReadingStatus.Live ? (dtcResult.Value?.Count ?? 0) : 0;

            results.Add(new AutoScanEcuResult(canId, name, vin, dtcCount, status, note));

            _logger.LogDebug("Auto-Scan: {Name} → Status={Status}, DTC={Count}", name, status, dtcCount);
        }

        var completedAt = DateTimeOffset.Now;
        var reportPath = SaveReport(results, startedAt, completedAt);

        _logger.LogInformation("Auto-Scan slutförd: {Count} ECU:er, rapport: {Path}", results.Count, reportPath);

        return CreateResult(results, startedAt, reportPath, completedAt);
    }

    private static async Task<ReadResult<T>> ReadWithTimeout<T>(
        Func<Task<ReadResult<T>>> readFunc,
        string label,
        uint canId,
        CancellationToken cancellationToken) where T : class
    {
        var readTask = readFunc();
        var completedTask = await Task.WhenAny(readTask, Task.Delay(EcuTimeout, cancellationToken)).ConfigureAwait(false);

        if (completedTask == readTask)
        {
            try
            {
                return await readTask.ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                return ReadResult<T>.Error($"Fel vid {label}-läsning: {ex.Message}");
            }
        }
        else
        {
            return ReadResult<T>.Error($"Timeout ({EcuTimeoutSeconds}s) vid {label}-läsning");
        }
    }

    private static (AutoScanEcuStatus Status, string Note) DetermineStatus(
        ReadResult<string> vinResult,
        ReadResult<IReadOnlyList<DtcRecord>> dtcResult)
    {
        if (vinResult.Status == ReadingStatus.Live)
        {
            var dtcCount = dtcResult.Status == ReadingStatus.Live ? (dtcResult.Value?.Count ?? 0) : 0;
            return dtcCount > 0
                ? (AutoScanEcuStatus.Fault, $"{dtcCount} DTC")
                : (AutoScanEcuStatus.Ok, "");
        }

        if (vinResult.Status == ReadingStatus.Unsupported)
        {
            return (AutoScanEcuStatus.NoResponse, vinResult.Message ?? "Stöds ej");
        }

        if (vinResult.Status == ReadingStatus.Disconnected)
        {
            return (AutoScanEcuStatus.NoResponse, "Frånkopplad");
        }

        return (AutoScanEcuStatus.NoResponse, vinResult.Message ?? "Fel/Timeout");
    }

    private static IEnumerable<AutoScanEcuResult> CreateSkippedResults(
        IReadOnlyList<UdsEcuAddress> ecus,
        int startIndex)
    {
        for (var i = startIndex; i < ecus.Count; i++)
        {
            yield return new AutoScanEcuResult(
                (uint)ecus[i].CanId,
                ecus[i].Name,
                "",
                0,
                AutoScanEcuStatus.Skipped,
                "Session stängdes");
        }
    }

    private static string SaveReport(
        IReadOnlyList<AutoScanEcuResult> results,
        DateTimeOffset startedAt,
        DateTimeOffset completedAt)
    {
        var logDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "AudiAIDiagnostic", "logs");

        Directory.CreateDirectory(logDir);

        var fileName = $"AutoScan_{startedAt:yyyyMMdd_HHmmss}.txt";
        var filePath = Path.Combine(logDir, fileName);

        var sb = new StringBuilder();
        sb.AppendLine("Audi A3 8P – Auto-Scan");
        sb.AppendLine($"Datum: {startedAt:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine($"Slutförd: {completedAt:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine($"Anslutning: VAS 6154 (D-PDU API)");
        sb.AppendLine();
        sb.AppendLine("Adr  | Namn                      | VIN / DTC          | Status");
        sb.AppendLine("-----|---------------------------|--------------------|-------");

        foreach (var r in results)
        {
            var adr = $"{r.CanId:X3}";
            var name = r.Name.Length > 27 ? r.Name[..27] : r.Name.PadRight(27);
            var vin = string.IsNullOrEmpty(r.Vin) ? "–" : (r.Vin.Length > 18 ? r.Vin[..18] : r.Vin.PadRight(18));
            var dtc = r.DtcCount > 0 ? $"{r.DtcCount} DTC" : "0 DTC";
            var vinDtc = $"{vin} | {dtc}".PadRight(20);
            var status = r.Status switch
            {
                AutoScanEcuStatus.Ok => "OK",
                AutoScanEcuStatus.Fault => "FEL",
                AutoScanEcuStatus.NoResponse => "INGEN SVAR",
                AutoScanEcuStatus.Skipped => "SKIPPAD",
                _ => "OKÄND"
            };
            var note = string.IsNullOrEmpty(r.Note) ? "" : $" ({r.Note})";

            sb.AppendLine($"{adr} | {name} | {vinDtc} | {status}{note}");
        }

        sb.AppendLine();
        sb.AppendLine($"Totalt: {results.Count} ECU:er");
        var ok = results.Count(r => r.Status == AutoScanEcuStatus.Ok);
        var fault = results.Count(r => r.Status == AutoScanEcuStatus.Fault);
        var noResp = results.Count(r => r.Status == AutoScanEcuStatus.NoResponse);
        var skipped = results.Count(r => r.Status == AutoScanEcuStatus.Skipped);
        sb.AppendLine($"OK: {ok} | FEL: {fault} | INGEN SVAR: {noResp} | SKIPPAD: {skipped}");

        File.WriteAllText(filePath, sb.ToString(), Encoding.UTF8);

        return filePath;
    }

    private static AutoScanResult CreateResult(
        IReadOnlyList<AutoScanEcuResult> results,
        DateTimeOffset startedAt,
        string reportPath,
        DateTimeOffset? completedAt = null)
    {
        return new AutoScanResult(results, reportPath, startedAt, completedAt ?? DateTimeOffset.Now);
    }
}