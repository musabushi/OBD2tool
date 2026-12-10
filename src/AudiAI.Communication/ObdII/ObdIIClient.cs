using System.Text;
using System.Text.Json;
using AudiAI.Core.Abstractions;
using AudiAI.Core.Bridge;
using AudiAI.Core.ObdII;
using AudiAI.Communication.Bridge;

namespace AudiAI.Communication.ObdII;

/// <summary>
/// OBD-II klient som kör över <see cref="BridgeClient"/> (bryggprotokollet). Skickar
/// OBD-II-begäranden som <c>obdRequest</c> och tar emot svar. Transportoberoende OBD-II-logik
/// finns i <see cref="ObdIIProtocol"/> och <see cref="ObdIIModeHandler"/>.
/// </summary>
public sealed class ObdIIClient : IOBDIIClient
{
    private readonly BridgeClient _bridge;
    private readonly int _channelId;

    public ObdIIClient(BridgeClient bridge, int channelId)
    {
        _bridge = bridge ?? throw new ArgumentNullException(nameof(bridge));
        _channelId = channelId;
    }

    public bool IsOpen => !_bridge.HasExited;

    public async Task OpenAsync(CancellationToken cancellationToken = default)
    {
        // Channel is assumed already opened by the caller (J2534DiagnosticSession or VAS session).
        // The bridge channel is open when HasExited is false.
        if (_bridge.HasExited)
        {
            throw new BridgeException(
                BridgeErrorCodes.BridgeUnavailable,
                "Bridge process has exited; cannot open OBD-II client.");
        }
    }

    public Task CloseAsync(CancellationToken cancellationToken = default)
    {
        // Channel close is handled by the session owner (CloseSession/Disconnect).
        return Task.CompletedTask;
    }

    public async Task<ObdIIResult> SendRequestAsync(
        ObdIIRequest request,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
    {
        if (_bridge.HasExited)
        {
            return ObdIIResult.Failed("Bridge process has exited.");
        }

        var hexData = ObdIIProtocol.EncodeHex(request);

        var response = await _bridge.SendAsync(
            BridgeMethods.ObdRequest,
            new ObdRequestParams(_channelId, hexData),
            cancellationToken).ConfigureAwait(false);

        var resultElement = response;
        var dataHex = resultElement.Deserialize<ObdRequestResult>(BridgeJson.Options)?.Data;

        if (string.IsNullOrEmpty(dataHex))
        {
            return ObdIIResult.Failed("Empty response from bridge.");
        }

        try
        {
            var obdResponse = ObdIIProtocol.DecodeHex(dataHex);

            // Negative response: [0x7F, mode, errorCode]
            if (obdResponse.Data.Count >= 1 && obdResponse.Mode == (byte)(request.Mode | 0x7F))
            {
                var errorCode = obdResponse.Data.Count >= 2 ? obdResponse.Data[1] : (byte)0;
                return ObdIIResult.Failed(
                    $"ECU negative response: mode 0x{request.Mode:X2}, error 0x{errorCode:X2}.");
            }

            return ObdIIResult.Ok(obdResponse);
        }
        catch (Exception ex) when (ex is FormatException or ObdIIProtocolException)
        {
            return ObdIIResult.Failed($"Failed to decode OBD-II response: {ex.Message}");
        }
    }

    public async ValueTask DisposeAsync()
    {
        // Nothing to dispose: BridgeClient lifetime is owned by the session.
        await Task.CompletedTask;
    }
}
