using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using AudiAI.Communication.Bridge;
using AudiAI.Communication.ObdII;
using AudiAI.Core.Abstractions;
using AudiAI.Core.Bridge;
using AudiAI.Core.Models;
using AudiAI.Core.ObdII;
using AudiAI.Core.Uds;

namespace AudiAI.Communication.Sessions;

/// <summary>
/// A J2534 diagnostic session. It wraps a <see cref="BridgeClient"/> that talks to the
/// 32-bit J2534 host process over stdin/stdout (the host from Task 2) and exposes the
/// read-only <see cref="IDiagnosticSession"/> surface: open, close and dispose.
/// The session owns the lifetime of its <see cref="BridgeClient"/> via <see cref="DisposeAsync"/>.
/// </summary>
public sealed class J2534DiagnosticSession : IDiagnosticSession
{
    private readonly BridgeClient _client;
    private int _deviceId = -1;
    private int _channelId = -1;
    private PingResult? _bridgeInformation;
    private ObdQualificationContext _qualificationContext = ObdQualificationContext.None;
    private ObdScenarioAuthorization? _scenarioAuthorization;

    // Legislated OBD-II on a 2007 Audi A3 8P runs ISO 15765-4 on 500 kbit/s CAN.
    private const string ObdProtocol = "ISO15765";
    private const int ObdBaud = 500_000;

    public J2534DiagnosticSession(BridgeClient client, ObdQualificationContext? qualificationContext = null)
    {
        _client = client ?? throw new System.ArgumentNullException(nameof(client));
        Id = Guid.NewGuid();
        _qualificationContext = qualificationContext ?? ObdQualificationContext.None;
        if (_qualificationContext.IsQualification)
        {
            _scenarioAuthorization = ObdScenarioAuthorization.For(_qualificationContext.Mode);
        }
    }

    /// <summary>Updates the qualification context for transport-boundary enforcement.</summary>
    internal void UpdateQualificationContext(ObdQualificationContext context)
    {
        _qualificationContext = context;
        if (context.IsQualification)
        {
            _scenarioAuthorization = ObdScenarioAuthorization.For(context.Mode);
        }
        else
        {
            _scenarioAuthorization = null;
        }
    }

    public Guid Id { get; }

    public string InterfaceName => "J2534";

    public bool IsOpen { get; private set; }

    /// <summary>True when the bridge is connected to a simulator.</summary>
    public bool IsSimulated => IsOpen && !_client.HasExited
        && _bridgeInformation is { Pong: true } bridge && bridge.IsSimulated;

    public UdsReadRoute? UdsReadRoute => IsOpen && !_client.HasExited
        && _bridgeInformation is { Pong: true, CorrelatesPhysicalIso15765: true } bridge
        ? new(J2534.IsoTpFraming.ObdRequestId, J2534.IsoTpFraming.FirstObdResponseId, "J2534 · ISO15765", bridge.IsSimulated)
        : null;

    public async Task<OperationResult> OpenAsync(CancellationToken cancellationToken = default)
    {
        if (IsOpen)
        {
            return OperationResult.Ok("J2534 session is already open.");
        }

        // If the bridge process died while a previous session was marked open,
        // drop the stale state so the user can reconnect honestly.
        if (_client.HasExited)
        {
            IsOpen = false;
            _deviceId = -1;
            _channelId = -1;
        }

        _bridgeInformation = null;
        try
        {
            _bridgeInformation = await _client.PingAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (BridgeException)
        {
            // Legacy hosts can still provide their existing session features.
        }
        _deviceId = await _client.OpenAsync(null, cancellationToken).ConfigureAwait(false);

        try
        {
            _channelId = await _client
                .ConnectAsync(_deviceId, ObdProtocol, ObdBaud, cancellationToken)
                .ConfigureAwait(false);
        }
        catch
        {
            // A device without a channel is useless; close it so the next attempt starts clean.
            try
            {
                await _client.CloseAsync(_deviceId, CancellationToken.None).ConfigureAwait(false);
            }
            catch
            {
                // Best effort: the bridge may already be gone.
            }

            _deviceId = -1;
            _channelId = -1;
            throw;
        }

        IsOpen = true;
        return OperationResult.Ok();
    }

    public async Task<OperationResult> CloseAsync(CancellationToken cancellationToken = default)
    {
        if (!IsOpen)
        {
            return OperationResult.Ok("J2534 session is not open.");
        }

        if (_client.HasExited)
        {
            // Transport is already dead; just clear local state.
            IsOpen = false;
            _deviceId = -1;
            _channelId = -1;
            return OperationResult.Ok("Bridge process had exited; session cleared.");
        }

        if (_channelId >= 0)
        {
            await _client.DisconnectAsync(_deviceId, _channelId, cancellationToken).ConfigureAwait(false);
            _channelId = -1;
        }

        await _client.CloseAsync(_deviceId, cancellationToken).ConfigureAwait(false);
        _deviceId = -1;
        IsOpen = false;
        return OperationResult.Ok();
    }

    /// <summary>Sends an OBD-II request over the open J2534 channel.</summary>
    public async Task<ObdIIResult> SendObdRequestAsync(
        ObdIIRequest request,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
    {
        if (!IsOpen)
        {
            return ObdIIResult.Failed("J2534 session is not open.");
        }

        if (_client.HasExited)
        {
            IsOpen = false;
            _deviceId = -1;
            _channelId = -1;
            return ObdIIResult.Failed("Bridge process has exited.");
        }

        // Qualification enforcement at transport boundary - BEFORE bridge transmission
        // Also enforce for explicitly invalidated contexts
        if ((_qualificationContext.IsQualification || _qualificationContext.IsInvalidated) && _scenarioAuthorization is not null)
        {
            var authFailure = _qualificationContext.ValidateAuthorization(
                _scenarioAuthorization,
                request,
                Id,
                J2534.IsoTpFraming.FirstObdResponseId);
            if (authFailure is not null)
            {
                return authFailure;
            }
        }
        // For invalidated context without scenario authorization (Mode=None), still validate
        else if (_qualificationContext.IsInvalidated)
        {
            var dummyAuth = ObdScenarioAuthorization.For(ObdQualificationMode.None);
            var authFailure = _qualificationContext.ValidateAuthorization(
                dummyAuth,
                request,
                Id,
                J2534.IsoTpFraming.FirstObdResponseId);
            if (authFailure is not null)
            {
                return authFailure;
            }
        }

        try
        {
            var response = await _client.SendAsync(
                BridgeMethods.ObdRequest,
                new ObdRequestParams(_channelId, ObdIIProtocol.EncodeHex(request)),
                cancellationToken).ConfigureAwait(false);

            var dataHex = response
                .Deserialize<ObdRequestResult>(BridgeJson.Options)?
                .Data;
            if (string.IsNullOrEmpty(dataHex))
            {
                return ObdIIResult.Failed("Empty response from bridge.");
            }

            var obdResponse = ObdIIProtocol.DecodeHex(dataHex) with
            {
                ResponderCanId = J2534.IsoTpFraming.FirstObdResponseId
            };

            // Negative response: [0x7F, mode, errorCode]
            if (obdResponse.Data.Count >= 1 && obdResponse.Mode == (byte)(request.Mode | 0x7F))
            {
                var errorCode = obdResponse.Data.Count >= 2 ? obdResponse.Data[1] : (byte)0;
                return ObdIIResult.Failed(
                    $"ECU negative response: mode 0x{request.Mode:X2}, error 0x{errorCode:X2}.");
            }

            return ObdIIResult.Ok(obdResponse);
        }
        catch (Exception ex)
        {
            return ObdIIResult.Failed($"OBD-II request failed: {ex.Message}");
        }
    }

    /// <summary>
    /// Read-only UDS request over the open J2534 channel. The driver handles ISO-TP framing and
    /// the bridge returns the bare ECU payload. Negative responses (7F) are returned with their bytes so
    /// the caller can decode the NRC instead of treating them as a transport failure.
    /// </summary>
    public async Task<UdsResult> SendUdsRequestAsync(
        int canId,
        byte[] payload,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
    {
        if (!IsOpen)
        {
            return UdsResult.Failed("J2534 session is not open.");
        }

        if (_client.HasExited)
        {
            IsOpen = false;
            _deviceId = -1;
            _channelId = -1;
            return UdsResult.Failed("Bridge process has exited.");
        }

        // Qualification enforcement at transport boundary - UDS rejected during OBD-II qualification
        if (_qualificationContext.IsQualification)
        {
            return UdsResult.Failed(
                "UDS-trafik är avstängd under kontrollerad OBD-II-kvalificering. Förfrågan skickades inte.");
        }

        var timeoutMs = (int)Math.Max(1, (timeout ?? TimeSpan.FromSeconds(1)).TotalMilliseconds);

        try
        {
            var response = await _client
                .SendUdsRequestAsync(_channelId, payload, canId, timeoutMs, cancellationToken)
                .ConfigureAwait(false);

            var data = string.IsNullOrEmpty(response.Data)
                ? Array.Empty<byte>()
                : Convert.FromHexString(response.Data);

            if (data.Length == 0)
            {
                return UdsResult.NoResponse("Inget svar från ECU inom tidsgränsen.");
            }

            if (UdsProtocol.TryParseNegative(data, out var service, out var nrc))
            {
                return UdsResult.Negative(
                    data,
                    $"ECU negative response: service 0x{service:X2}, NRC 0x{nrc:X2} ({UdsProtocol.NrcText(nrc)}).");
            }

            return UdsResult.Ok(data);
        }
        catch (BridgeException ex) when (ex.Code == BridgeErrorCodes.Timeout || ex.J2534Status == J2534Status.Timeout)
        {
            return UdsResult.Failed($"J2534-bryggan nådde tidsgränsen: {ex.Message}");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            return UdsResult.Failed($"UDS-förfrågan misslyckades: {ex.Message}");
        }
    }

    /// <summary>
    /// Read-only READ_VBATT over the bridge: voltage on the OBD connector in millivolts.
    /// Null when the session is not open or the bridge died.
    /// </summary>
    public async Task<int?> ReadBatteryMillivoltsAsync(CancellationToken cancellationToken = default)
    {
        if (!IsOpen || _client.HasExited)
        {
            if (_client.HasExited)
            {
                IsOpen = false;
                _deviceId = -1;
                _channelId = -1;
            }

            return null;
        }

        try
        {
            var result = await _client.ReadBatteryVoltageAsync(_deviceId, cancellationToken).ConfigureAwait(false);
            return result.Millivolts;
        }
        catch (Exception)
        {
            // READ_VBATT is a best-effort reading for the corner gauge; never fail the session.
            return null;
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (IsOpen && !_client.HasExited)
        {
            IsOpen = false;
            try
            {
                if (_channelId >= 0)
                {
                    await _client.DisconnectAsync(_deviceId, _channelId, CancellationToken.None).ConfigureAwait(false);
                    _channelId = -1;
                }

                await _client.CloseAsync(_deviceId, CancellationToken.None).ConfigureAwait(false);
                _deviceId = -1;
            }
            catch
            {
                // Best-effort close: the transport may already be gone.
            }
        }
        else if (IsOpen && _client.HasExited)
        {
            IsOpen = false;
            _deviceId = -1;
            _channelId = -1;
        }

        await _client.DisposeAsync().ConfigureAwait(false);
    }
}
