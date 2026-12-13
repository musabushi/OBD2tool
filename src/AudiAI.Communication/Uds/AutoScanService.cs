using System.Text;
using AudiAI.Core.Models;
using Microsoft.Extensions.Logging;

namespace AudiAI.Communication.Uds;

public sealed class AutoScanService : IAutoScanService
{
    private static readonly TimeSpan ReadTimeout = TimeSpan.FromSeconds(3);

    private readonly UdsService _uds;
    private readonly ILogger<AutoScanService> _logger;
    private readonly string _reportDirectory;

    public AutoScanService(UdsService uds, ILogger<AutoScanService> logger)
        : this(uds, logger, Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AudiAIDiagnostic", "logs"))
    {
    }

    internal AutoScanService(UdsService uds, ILogger<AutoScanService> logger, string reportDirectory)
    {
        _uds = uds ?? throw new ArgumentNullException(nameof(uds));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _reportDirectory = Path.GetFullPath(reportDirectory);
    }

    public Task<UdsReadContext?> FindReadContextAsync(CancellationToken cancellationToken = default) =>
        _uds.FindReadContextAsync(cancellationToken);

    public async Task<AutoScanResult> RunAsync(UdsReadContext context, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();
        var started = DateTimeOffset.UtcNow;
        var source = context.Source;
        var canId = (uint)source.Route.RequestCanId;
        var target = $"Fysisk rutt 0x{canId:X3}";

        if (!_uds.IsCurrent(context))
        {
            return new AutoScanResult(
                [new(canId, target, "", 0, AutoScanEcuStatus.Skipped, "Den valda sessionen har stängts.")],
                string.Empty, started, DateTimeOffset.UtcNow) { Source = source };
        }

        var vin = await ReadAsync(() => _uds.ReadVinUdsAsync(context, ReadTimeout, cancellationToken), cancellationToken)
            .ConfigureAwait(false);
        var dtcs = await ReadAsync(() => _uds.ReadDtcsUdsAsync(context, timeout: ReadTimeout, cancellationToken: cancellationToken),
            cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();

        var result = Classify(canId, target, vin, dtcs);
        var completed = DateTimeOffset.UtcNow;
        var report = await SaveReportAsync(source, result, started, completed).ConfigureAwait(false);
        _logger.LogInformation("Auto Scan avslutades för session {SessionId} med utfall {Status}", source.SessionId, result.Status);
        return new AutoScanResult([result], report, started, completed) { Source = source };
    }

    private static async Task<ReadResult<T>> ReadAsync<T>(
        Func<Task<ReadResult<T>>> read, CancellationToken cancellationToken) where T : class
    {
        try
        {
            return await read().ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            return ReadResult<T>.Error(ex.Message);
        }
    }

    private static AutoScanEcuResult Classify(
        uint canId, string target, ReadResult<string> vin, ReadResult<IReadOnlyList<DtcRecord>> dtcs)
    {
        var codes = dtcs.Status == ReadingStatus.Live ? dtcs.Value : null;
        var hasVin = vin.Status == ReadingStatus.Live && VehicleIdentificationNumber.IsValid(vin.Value);
        var status = codes switch
        {
            { Count: > 0 } => AutoScanEcuStatus.Fault,
            { Count: 0 } => AutoScanEcuStatus.Ok,
            _ when hasVin => AutoScanEcuStatus.Responded,
            _ when (vin.CorrelatedResponse || dtcs.CorrelatedResponse)
                && (vin.Status == ReadingStatus.Unsupported || dtcs.Status == ReadingStatus.Unsupported)
                => AutoScanEcuStatus.Unsupported,
            _ when vin.CorrelatedResponse || dtcs.CorrelatedResponse => AutoScanEcuStatus.Responded,
            _ when vin.Status == ReadingStatus.NoResponse && dtcs.Status == ReadingStatus.NoResponse
                => AutoScanEcuStatus.NoResponse,
            _ when vin.Status == ReadingStatus.Disconnected && dtcs.Status == ReadingStatus.Disconnected
                => AutoScanEcuStatus.Skipped,
            _ => AutoScanEcuStatus.CommunicationError
        };
        var note = string.Join(" · ", new[] { FormatIssue("VIN", vin.Message), FormatIssue("DTC", dtcs.Message) }
            .Where(item => item.Length > 0));
        return new AutoScanEcuResult(canId, target, hasVin ? vin.Value! : string.Empty, codes?.Count ?? 0, status, note)
        {
            DtcReadSucceeded = codes is not null
        };
    }

    private static string FormatIssue(string field, string message) => string.IsNullOrWhiteSpace(message)
        ? string.Empty : $"{field} · {message}";

    private async Task<string> SaveReportAsync(
        AutoScanSource source, AutoScanEcuResult result, DateTimeOffset started, DateTimeOffset completed)
    {
        Directory.CreateDirectory(_reportDirectory);
        var path = Path.Combine(_reportDirectory, $"AutoScan_{started:yyyyMMdd_HHmmss}_{Guid.NewGuid():N}.txt");
        var text = new StringBuilder()
            .AppendLine("DiagCore AI · Auto-Scan")
            .AppendLine($"Adapter · {source.Adapter}")
            .AppendLine($"Session · {source.SessionId}")
            .AppendLine($"Datakälla · {(source.Route.IsSimulated ? "Simulator" : "Diagnossession")}")
            .AppendLine($"Rutt · {source.Route.Transport} · 0x{source.Route.RequestCanId:X3} → 0x{source.Route.ResponseCanId:X3}")
            .AppendLine($"Start · {started:O}")
            .AppendLine($"Slut · {completed:O}")
            .AppendLine($"Utfall · {result.Status}")
            .AppendLine($"VIN · {(string.IsNullOrEmpty(result.Vin) ? "Ej läst" : result.Vin)}")
            .AppendLine($"Felkoder · {result.VerifiedDtcCount?.ToString() ?? "Ej verifierat"}")
            .AppendLine(result.Note);
        await File.WriteAllTextAsync(path, text.ToString(), Encoding.UTF8).ConfigureAwait(false);
        return path;
    }
}
