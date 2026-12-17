namespace AudiAI.Core.Models;

/// <summary>
/// Result of a read-only read operation. <see cref="Value"/> is only set when
/// <see cref="Status"/> is <see cref="ReadingStatus.Live"/>.
/// </summary>
public sealed record ReadResult<T>(ReadingStatus Status, T? Value, string Message) where T : class
{
    public bool CorrelatedResponse { get; init; }

    public static ReadResult<T> Live(T value) =>
        new(ReadingStatus.Live, value, string.Empty);

    public static ReadResult<T> Disconnected() =>
        new(ReadingStatus.Disconnected, null, "Ingen öppen session.");

    public static ReadResult<T> Unsupported(string message) =>
        new(ReadingStatus.Unsupported, null, message);

    public static ReadResult<T> Error(string message) =>
        new(ReadingStatus.Error, null, message);

    public static ReadResult<T> NoResponse(string message) =>
        new(ReadingStatus.NoResponse, null, message);
}
