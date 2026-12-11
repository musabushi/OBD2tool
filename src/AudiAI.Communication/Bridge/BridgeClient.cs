using System.Diagnostics;
using System.Text;
using System.Text.Json;
using AudiAI.Core.Bridge;

namespace AudiAI.Communication.Bridge;

/// <summary>
/// Client for the 32-bit bridge. Speaks one JSON request/response per line over a stream pair
/// and enforces a timeout on every call. The client owns the streams and, when it started the
/// process itself, the process.
/// </summary>
public sealed class BridgeClient : IAsyncDisposable
{
    private readonly StreamReader _reader;
    private readonly StreamWriter _writer;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly Process? _process;
    private int _nextId;
    private bool _disposed;

    public BridgeClient(Stream input, Stream output, TimeSpan? timeout = null, Process? process = null)
    {
        _reader = new StreamReader(
            input ?? throw new ArgumentNullException(nameof(input)),
            new UTF8Encoding(false),
            detectEncodingFromByteOrderMarks: false,
            bufferSize: 1024,
            leaveOpen: false);
        _writer = new StreamWriter(
            output ?? throw new ArgumentNullException(nameof(output)),
            new UTF8Encoding(false),
            bufferSize: 1024,
            leaveOpen: false)
        {
            AutoFlush = true
        };
        Timeout = timeout ?? TimeSpan.FromSeconds(10);
        _process = process;
    }

    /// <summary>Maximum time to wait for one response before the call fails with <c>Timeout</c>.</summary>
    public TimeSpan Timeout { get; }

    public bool HasExited => _process?.HasExited ?? false;

    /// <summary>
    /// Starts a bridge process and talks to it over its stdin/stdout. The bridge must implement
    /// the line protocol; <c>AudiAI.Bridge32 --bridge</c> does.
    /// </summary>
    public static BridgeClient StartProcess(
        string executablePath,
        IEnumerable<string>? arguments = null,
        TimeSpan? timeout = null)
    {
        if (!File.Exists(executablePath))
        {
            throw new BridgeException(
                BridgeErrorCodes.BridgeUnavailable,
                $"Bridge executable not found: {executablePath}");
        }

        var startInfo = new ProcessStartInfo(executablePath)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true
        };

        if (arguments is not null)
        {
            foreach (var argument in arguments)
            {
                startInfo.ArgumentList.Add(argument);
            }
        }

        Process? process = null;
        try
        {
            process = Process.Start(startInfo)
                ?? throw new BridgeException(
                    BridgeErrorCodes.BridgeUnavailable,
                    $"The bridge process could not be started: {executablePath}");

            return new BridgeClient(process.StandardOutput.BaseStream, process.StandardInput.BaseStream, timeout, process);
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or IOException)
        {
            process?.Dispose();
            throw new BridgeException(
                BridgeErrorCodes.BridgeUnavailable,
                $"The bridge process could not be started: {ex.Message}");
        }
    }

    public async Task<PingResult> PingAsync(CancellationToken cancellationToken = default) =>
        Deserialize<PingResult>(await SendAsync(BridgeMethods.Ping, null, cancellationToken).ConfigureAwait(false));

    public async Task<int> OpenAsync(string? deviceName = null, CancellationToken cancellationToken = default)
    {
        var result = Deserialize<OpenResult>(
            await SendAsync(BridgeMethods.Open, new OpenParams(deviceName), cancellationToken).ConfigureAwait(false));
        return result.DeviceId;
    }

    public async Task CloseAsync(int deviceId, CancellationToken cancellationToken = default) =>
        await SendAsync(BridgeMethods.Close, new CloseParams(deviceId), cancellationToken).ConfigureAwait(false);

    public async Task<int> ConnectAsync(
        int deviceId,
        string protocol,
        int baud,
        CancellationToken cancellationToken = default)
    {
        var result = Deserialize<ConnectResult>(
            await SendAsync(
                BridgeMethods.Connect,
                new ConnectParams(deviceId, protocol, baud),
                cancellationToken).ConfigureAwait(false));
        return result.ChannelId;
    }

    public async Task DisconnectAsync(
        int deviceId,
        int channelId,
        CancellationToken cancellationToken = default) =>
        await SendAsync(
            BridgeMethods.Disconnect,
            new DisconnectParams(deviceId, channelId),
            cancellationToken).ConfigureAwait(false);

    /// <summary>
    /// Read-only UDS request/response on a configurable CAN id (default 0x7E0, engine).
    /// The bridge only transports the payload; the caller is responsible for using read
    /// services only.
    /// </summary>
    public async Task<UdsRequestResult> SendUdsRequestAsync(
        int channelId,
        byte[] payload,
        int? canId = null,
        int timeoutMs = 1000,
        CancellationToken cancellationToken = default) =>
        Deserialize<UdsRequestResult>(
            await SendAsync(
                BridgeMethods.UdsRequest,
                new UdsRequestParams(channelId, Convert.ToHexString(payload), canId, timeoutMs),
                cancellationToken).ConfigureAwait(false));

    /// <summary>
    /// Read-only READ_VBATT: the voltage the adapter measures on the vehicle connector.
    /// Never sends anything to the vehicle.
    /// </summary>
    public async Task<BatteryVoltageResult> ReadBatteryVoltageAsync(
        int deviceId,
        CancellationToken cancellationToken = default) =>
        Deserialize<BatteryVoltageResult>(
            await SendAsync(
                BridgeMethods.BatteryVoltage,
                new BatteryVoltageParams(deviceId),
                cancellationToken).ConfigureAwait(false));

    internal async Task<JsonElement> SendAsync(
        string method,
        object? parameters,
        CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var id = ++_nextId;
            var request = new BridgeRequest(
                BridgeProtocol.Version,
                id,
                method,
                parameters is null
                    ? null
                    : JsonSerializer.SerializeToElement(parameters, BridgeJson.Options));

            try
            {
                await _writer.WriteLineAsync(BridgeJson.Serialize(request)).ConfigureAwait(false);
                await _writer.FlushAsync().ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is IOException or ObjectDisposedException)
            {
                throw new BridgeException(
                    BridgeErrorCodes.BridgeUnavailable,
                    $"The bridge is not accepting requests: {ex.Message}");
            }

            using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutSource.CancelAfter(Timeout);

            string? line;
            try
            {
                line = await _reader.ReadLineAsync(timeoutSource.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                throw new BridgeException(
                    BridgeErrorCodes.Timeout,
                    $"The bridge did not answer {method} within {Timeout.TotalSeconds:0.#} s.");
            }

            if (line is null)
            {
                throw new BridgeException(BridgeErrorCodes.BridgeUnavailable, "The bridge closed the connection.");
            }

            BridgeResponse response;
            try
            {
                response = BridgeJson.Deserialize<BridgeResponse>(line)
                    ?? throw new JsonException("The response was empty.");
            }
            catch (JsonException ex)
            {
                throw new BridgeException(
                    BridgeErrorCodes.InvalidResponse,
                    $"The bridge sent an unreadable response: {ex.Message}");
            }

            if (response.Version != BridgeProtocol.Version || response.Id != id)
            {
                throw new BridgeException(
                    BridgeErrorCodes.InvalidResponse,
                    $"The bridge answered request {response.Id} with protocol version {response.Version}.");
            }

            if (!response.Ok)
            {
                throw new BridgeException(
                    response.Error?.Code ?? BridgeErrorCodes.InternalError,
                    response.Error?.Message ?? "The bridge reported an error without a message.",
                    response.Error?.J2534Status);
            }

            return response.Result ?? JsonSerializer.SerializeToElement(new { }, BridgeJson.Options);
        }
        finally
        {
            _gate.Release();
        }
    }

    private static T Deserialize<T>(JsonElement element) where T : class =>
        element.Deserialize<T>(BridgeJson.Options)
        ?? throw new BridgeException(
            BridgeErrorCodes.InvalidResponse,
            "The bridge response did not contain the expected result.");

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        try
        {
            await _writer.DisposeAsync().ConfigureAwait(false);
        }
        catch (IOException)
        {
            // The bridge has already closed its end.
        }

        _reader.Dispose();
        _gate.Dispose();

        if (_process is not null)
        {
            try
            {
                if (!_process.HasExited)
                {
                    _process.StandardInput.Close();
                }
            }
            catch (Exception ex) when (ex is IOException or InvalidOperationException)
            {
                // The process is already gone.
            }

            if (!_process.WaitForExit(2000))
            {
                try
                {
                    _process.Kill(entireProcessTree: true);
                }
                catch (InvalidOperationException)
                {
                    // The process exited between the check and the kill.
                }
            }

            _process.Dispose();
        }
    }
}
