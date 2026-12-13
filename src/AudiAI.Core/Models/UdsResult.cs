namespace AudiAI.Core.Models;

/// <summary>
/// Result of one read-only UDS request/response. <see cref="Data"/> is the raw response
/// payload; on a negative response it carries <c>7F service NRC</c> so the caller can decode
/// the reason. <see cref="Success"/> is true only for a positive response.
/// </summary>
public sealed record UdsResult(bool Success, IReadOnlyList<byte> Data, string Message)
{
    public bool NoReply { get; init; }

    public static UdsResult Ok(byte[] data) => new(true, data, string.Empty);

    /// <summary>The ECU answered with a UDS negative response (<c>7F</c>).</summary>
    public static UdsResult Negative(byte[] data, string message) => new(false, data, message);

    public static UdsResult Failed(string message) => new(false, Array.Empty<byte>(), message);

    public static UdsResult NoResponse(string message) => Failed(message) with { NoReply = true };
}
