using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AudiAI.Core.Bridge;

/// <summary>One request line. <c>id</c> is chosen by the caller and echoed in the response.</summary>
public sealed record BridgeRequest(
    [property: JsonPropertyName("v")] int Version,
    [property: JsonPropertyName("id")] int Id,
    [property: JsonPropertyName("method")] string Method,
    [property: JsonPropertyName("params")] JsonElement? Params);

/// <summary>One response line. Exactly one of <see cref="Result"/> and <see cref="Error"/> is set.</summary>
public sealed record BridgeResponse(
    [property: JsonPropertyName("v")] int Version,
    [property: JsonPropertyName("id")] int Id,
    [property: JsonPropertyName("ok")] bool Ok,
    [property: JsonPropertyName("result")] JsonElement? Result,
    [property: JsonPropertyName("error")] BridgeError? Error);

public sealed record BridgeError(
    [property: JsonPropertyName("code")] string Code,
    [property: JsonPropertyName("message")] string Message,
    [property: JsonPropertyName("j2534Status")] int? J2534Status);

/// <summary>Wire-format helpers shared by the client and the bridge.</summary>
public static class BridgeJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        // Keep messages readable in logs: the protocol is never embedded in HTML.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public static string Serialize<T>(T value) => JsonSerializer.Serialize(value, Options);

    public static T? Deserialize<T>(string line) => JsonSerializer.Deserialize<T>(line, Options);
}

/// <summary>Parameters and results are small records so both sides share one shape.</summary>
public sealed record OpenParams(string? DeviceName);

public sealed record CloseParams(int DeviceId);

public sealed record ConnectParams(int DeviceId, string? Protocol, int Baud);

public sealed record DisconnectParams(int DeviceId, int ChannelId);

public sealed record PingResult(bool Pong, int Protocol, string Backend)
{
    public bool CorrelatesPhysicalIso15765 { get; init; }
    public bool IsSimulated { get; init; }
}

public sealed record OpenResult(int DeviceId);

public sealed record ConnectResult(int ChannelId);

public sealed record ObdRequestParams(int ChannelId, string Data);

public sealed record ObdRequestResult(string Data);

/// <summary>Read-only UDS request. <c>canId</c> defaults to the engine ECU (0x7E0).</summary>
public sealed record UdsRequestParams(int ChannelId, string Data, int? CanId = null, int? TimeoutMs = null);

public sealed record UdsRequestResult(string Data);

public sealed record BatteryVoltageParams(int DeviceId);

public sealed record BatteryVoltageResult(int Millivolts, double Volts);
