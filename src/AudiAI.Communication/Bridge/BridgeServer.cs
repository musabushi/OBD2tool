using System.Text.Json;
using AudiAI.Communication.ObdII;
using AudiAI.Core.Bridge;
using AudiAI.Core.ObdII;
using AudiAI.Core.Uds;
using ObdIIMode = AudiAI.Core.ObdII.ObdIIMode;

namespace AudiAI.Communication.Bridge;

/// <summary>
/// Request/response loop for the 32-bit bridge. It reads one JSON request per line from
/// <c>stdin</c>, dispatches it to an <see cref="IPassThruApi"/> and writes exactly one JSON
/// response per line to <c>stdout</c>. Nothing else is ever written to stdout, so the stream
/// stays parseable.
/// </summary>
public sealed class BridgeServer
{
    private readonly IPassThruApi _api;
    private readonly TextReader _input;
    private readonly TextWriter _output;
    private readonly Action<string>? _log;
    private readonly ObdQualificationContext _qualificationContext;
    private readonly ObdScenarioAuthorization? _scenarioAuthorization;

    public BridgeServer(IPassThruApi api, TextReader input, TextWriter output, Action<string>? log = null,
        ObdQualificationContext? qualificationContext = null)
    {
        _api = api ?? throw new ArgumentNullException(nameof(api));
        _input = input ?? throw new ArgumentNullException(nameof(input));
        _output = output ?? throw new ArgumentNullException(nameof(output));
        _log = log;
        _qualificationContext = qualificationContext ?? ObdQualificationContext.None;
        if (_qualificationContext.IsQualification)
        {
            _scenarioAuthorization = ObdScenarioAuthorization.For(_qualificationContext.Mode);
        }
    }

    public string Backend => _api.Name;

    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            string? line;
            try
            {
                line = await _input.ReadLineAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            if (line is null)
            {
                break;
            }

            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            var response = Handle(line);
            await _output.WriteLineAsync(BridgeJson.Serialize(response)).ConfigureAwait(false);
            await _output.FlushAsync().ConfigureAwait(false);
        }
    }

    /// <summary>Handles a single request line. Public so the protocol can be tested without a process.</summary>
    public BridgeResponse Handle(string line)
    {
        BridgeRequest? request;
        try
        {
            request = BridgeJson.Deserialize<BridgeRequest>(line);
        }
        catch (JsonException ex)
        {
            _log?.Invoke($"Invalid request: {ex.Message}");
            return Error(0, BridgeErrorCodes.InvalidRequest, "Request is not valid JSON.");
        }

        if (request is null)
        {
            return Error(0, BridgeErrorCodes.InvalidRequest, "Request is empty.");
        }

        if (request.Version != BridgeProtocol.Version)
        {
            return Error(
                request.Id,
                BridgeErrorCodes.ProtocolVersion,
                $"This bridge speaks protocol version {BridgeProtocol.Version}, not {request.Version}.");
        }

        if (string.IsNullOrWhiteSpace(request.Method))
        {
            return Error(request.Id, BridgeErrorCodes.InvalidRequest, "Request has no method.");
        }

        try
        {
            return request.Method switch
            {
                BridgeMethods.Ping => Ok(
                    request.Id,
                    new PingResult(true, BridgeProtocol.Version, _api.Name)
                    {
                        CorrelatesPhysicalIso15765 = _api is J2534.J2534NativeApi or SimulatedPassThru,
                        IsSimulated = _api is SimulatedPassThru
                    }),
                BridgeMethods.Open => HandleOpen(request),
                BridgeMethods.Close => HandleClose(request),
                BridgeMethods.Connect => HandleConnect(request),
                BridgeMethods.Disconnect => HandleDisconnect(request),
                BridgeMethods.ObdRequest => HandleObdRequest(request),
                BridgeMethods.UdsRequest => HandleUdsRequest(request),
                BridgeMethods.BatteryVoltage => HandleBatteryVoltage(request),
                _ => Error(
                    request.Id,
                    BridgeErrorCodes.UnknownMethod,
                    $"Method '{request.Method}' is not supported. The bridge only opens, closes, connects, disconnects and reads (obdRequest, udsRequest, batteryVoltage).")
            };
        }
        catch (PassThruException ex)
        {
            _log?.Invoke($"{request.Method} failed: {ex.Status}(0x{ex.Status:X2}) {ex.StatusText} - {ex.Message}");
            return Error(request.Id, BridgeErrorCodes.PassThruError, ex.StatusText, ex.Status);
        }
        catch (BadRequestException ex)
        {
            return Error(request.Id, BridgeErrorCodes.InvalidRequest, ex.Message);
        }
        catch (JsonException ex)
        {
            return Error(request.Id, BridgeErrorCodes.InvalidRequest, ex.Message);
        }
        catch (Exception ex)
        {
            _log?.Invoke($"{request.Method} crashed: {ex}");
            return Error(request.Id, BridgeErrorCodes.InternalError, ex.Message);
        }
    }

    private BridgeResponse HandleOpen(BridgeRequest request)
    {
        OpenParams? parameters = null;
        if (request.Params is { ValueKind: JsonValueKind.Object } element)
        {
            parameters = element.Deserialize<OpenParams>(BridgeJson.Options);
        }

        var deviceId = _api.Open(parameters?.DeviceName);
        return Ok(request.Id, new OpenResult(deviceId));
    }

    private BridgeResponse HandleClose(BridgeRequest request)
    {
        _api.Close(RequireParams<CloseParams>(request).DeviceId);
        return Ok(request.Id, new { closed = true });
    }

    private BridgeResponse HandleConnect(BridgeRequest request)
    {
        var parameters = RequireParams<ConnectParams>(request);
        if (string.IsNullOrWhiteSpace(parameters.Protocol))
        {
            throw new BadRequestException("connect requires a protocol name.");
        }

        if (parameters.Baud <= 0)
        {
            throw new BadRequestException("connect requires a positive baud rate.");
        }

        var channelId = _api.Connect(parameters.DeviceId, parameters.Protocol, parameters.Baud);
        return Ok(request.Id, new ConnectResult(channelId));
    }

    private BridgeResponse HandleDisconnect(BridgeRequest request)
    {
        var parameters = RequireParams<DisconnectParams>(request);
        _api.Disconnect(parameters.DeviceId, parameters.ChannelId);
        return Ok(request.Id, new { disconnected = true });
    }

    private BridgeResponse HandleObdRequest(BridgeRequest request)
    {
        var parameters = RequireParams<ObdRequestParams>(request);

        if (string.IsNullOrWhiteSpace(parameters.Data))
        {
            throw new BadRequestException("obdRequest requires a non-empty 'data' field (hex-encoded).");
        }

        byte[] requestBytes;
        try
        {
            requestBytes = Convert.FromHexString(parameters.Data);
        }
        catch (FormatException ex)
        {
            throw new BadRequestException($"obdRequest 'data' is not valid hex: {ex.Message}");
        }

        // Qualification enforcement at bridge boundary - BEFORE native WriteMsgs
        // Also enforce for explicitly invalidated contexts
        if ((_qualificationContext.IsQualification || _qualificationContext.IsInvalidated) && _scenarioAuthorization is not null)
        {
            var obdRequest = new ObdIIRequest(requestBytes[0], requestBytes.Length > 1 ? requestBytes[1] : (byte)0,
                requestBytes.Length > 2 ? requestBytes[2..] : Array.Empty<byte>());

            var authFailure = _qualificationContext.ValidateAuthorization(
                _scenarioAuthorization,
                obdRequest,
                Guid.Empty, // Bridge doesn't track session ID
                0); // Bridge doesn't track responder
            if (authFailure is not null)
            {
                _log?.Invoke($"Kvalificering: OBD-förfrågan avvisad vid brygggräns - {authFailure.Message}");
                return Error(request.Id, BridgeErrorCodes.InvalidRequest, authFailure.Message);
            }
        }
        // For invalidated context without scenario authorization (Mode=None), still validate
        else if (_qualificationContext.IsInvalidated)
        {
            var dummyAuth = ObdScenarioAuthorization.For(ObdQualificationMode.None);
            var obdRequest = new ObdIIRequest(requestBytes[0], requestBytes.Length > 1 ? requestBytes[1] : (byte)0,
                requestBytes.Length > 2 ? requestBytes[2..] : Array.Empty<byte>());

            var authFailure = _qualificationContext.ValidateAuthorization(
                dummyAuth,
                obdRequest,
                Guid.Empty,
                0);
            if (authFailure is not null)
            {
                _log?.Invoke($"Kvalificering: OBD-förfrågan avvisad vid brygggräns - {authFailure.Message}");
                return Error(request.Id, BridgeErrorCodes.InvalidRequest, authFailure.Message);
            }
        }

        // Keep the existing app request shapes, including the zero placeholder for Mode 03/07
        // and the optional frame number for Mode 02.
        if (requestBytes is not (
            [ObdIIMode.ShowCurrentData or ObdIIMode.RequestVehicleInformation, _] or
            [ObdIIMode.ShowFreezeFrameData, _] or [ObdIIMode.ShowFreezeFrameData, _, _] or
            [ObdIIMode.ShowConfirmedDTCs or ObdIIMode.ShowPendingDTCs] or
            [ObdIIMode.ShowConfirmedDTCs or ObdIIMode.ShowPendingDTCs, 0]))
        {
            throw new BadRequestException("obdRequest requires a supported read-only mode and payload length.");
        }

        var writeStatus = _api.WriteMsgs(parameters.ChannelId, requestBytes);
        _log?.Invoke($"obdRequest: wrote {writeStatus} bytes on channel {parameters.ChannelId}");

        var buffer = new byte[4096];
        var bytesRead = _api.ReadMsgs(parameters.ChannelId, buffer, out var numMsgs, 1000);
        _log?.Invoke($"obdRequest: read {bytesRead} byte(s) in {numMsgs} message(s) on channel {parameters.ChannelId}");

        var responseBytes = bytesRead > 0 ? buffer.Take(bytesRead).ToArray() : Array.Empty<byte>();

        return Ok(request.Id, new ObdRequestResult(Convert.ToHexString(responseBytes)));
    }

    /// <summary>
    /// Read-only UDS request/response on a configurable CAN id (default 0x7E0, engine).
    /// The response is expected on <c>canId + 8</c>. The bridge only forwards the
    /// project's supported read services (0x22, 0x19 0x02).
    /// </summary>
    private BridgeResponse HandleUdsRequest(BridgeRequest request)
    {
        // Qualification enforcement at bridge boundary - UDS rejected during OBD-II qualification
        if (_qualificationContext.IsQualification)
        {
            _log?.Invoke($"Kvalificering: UDS-förfrågan avvisad vid brygggräns - OBD-II-kvalificering är aktiv");
            return Error(request.Id, BridgeErrorCodes.InvalidRequest,
                "UDS-trafik är avstängd under kontrollerad OBD-II-kvalificering. Förfrågan skickades inte.");
        }

        var parameters = RequireParams<UdsRequestParams>(request);

        if (string.IsNullOrWhiteSpace(parameters.Data))
        {
            throw new BadRequestException("udsRequest requires a non-empty 'data' field (hex-encoded).");
        }

        byte[] requestBytes;
        try
        {
            requestBytes = Convert.FromHexString(parameters.Data);
        }
        catch (FormatException ex)
        {
            throw new BadRequestException($"udsRequest 'data' is not valid hex: {ex.Message}");
        }

        if (!UdsProtocol.IsReadOnlyRequest(requestBytes))
        {
            throw new BadRequestException("udsRequest requires a supported read-only service and payload length.");
        }

        var canId = parameters.CanId ?? 0x7E0;
        if (canId is < 0 or > 0x7FF)
        {
            throw new BadRequestException("udsRequest 'canId' must be an 11-bit CAN id.");
        }

        var timeoutMs = parameters.TimeoutMs ?? 1000;
        if (timeoutMs <= 0)
        {
            throw new BadRequestException("udsRequest 'timeoutMs' must be positive.");
        }

        var writeStatus = _api.WriteMsgs(parameters.ChannelId, requestBytes, canId);
        _log?.Invoke($"udsRequest: wrote {writeStatus} bytes on channel {parameters.ChannelId} (canId 0x{canId:X})");

        var buffer = new byte[4096];
        var bytesRead = _api.ReadMsgs(parameters.ChannelId, buffer, out var numMsgs, timeoutMs, canId + 8);
        _log?.Invoke($"udsRequest: read {bytesRead} byte(s) in {numMsgs} message(s) on channel {parameters.ChannelId}");

        var responseBytes = bytesRead > 0 ? buffer.Take(bytesRead).ToArray() : Array.Empty<byte>();

        return Ok(request.Id, new UdsRequestResult(Convert.ToHexString(responseBytes)));
    }

    /// <summary>Read-only READ_VBATT: the voltage the adapter measures on the OBD connector.</summary>
    private BridgeResponse HandleBatteryVoltage(BridgeRequest request)
    {
        var parameters = RequireParams<BatteryVoltageParams>(request);
        var millivolts = _api.ReadBatteryMillivolts(parameters.DeviceId);
        return Ok(request.Id, new AudiAI.Core.Bridge.BatteryVoltageResult(millivolts, millivolts / 1000.0));
    }

    private static T RequireParams<T>(BridgeRequest request) where T : class
    {
        if (request.Params is not { ValueKind: JsonValueKind.Object } element)
        {
            throw new BadRequestException($"Method '{request.Method}' requires an object in 'params'.");
        }

        return element.Deserialize<T>(BridgeJson.Options)
            ?? throw new BadRequestException($"Parameters for '{request.Method}' are invalid.");
    }

    private static BridgeResponse Ok(int id, object result) =>
        new(
            BridgeProtocol.Version,
            id,
            Ok: true,
            JsonSerializer.SerializeToElement(result, BridgeJson.Options),
            Error: null);

    private static BridgeResponse Error(int id, string code, string message, int? j2534Status = null) =>
        new(
            BridgeProtocol.Version,
            id,
            Ok: false,
            Result: null,
            new BridgeError(code, message, j2534Status));

    private sealed class BadRequestException : Exception
    {
        public BadRequestException(string message) : base(message)
        {
        }
    }
}
