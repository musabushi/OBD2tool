namespace AudiAI.Core.Abstractions;

/// <summary>Outcome of an operation that is allowed to fail without throwing.</summary>
public readonly record struct OperationResult(bool Success, string Message)
{
    public static OperationResult Ok(string message = "") => new(true, message);

    public static OperationResult NotSupported(string message) => new(false, message);

    public static OperationResult Failed(string message) => new(false, message);
}

/// <summary>Outcome of an operation returning a value that is allowed to fail without throwing.</summary>
public readonly record struct OperationResult<T>(bool Success, T? Value, string Message)
{
    public static OperationResult<T> Ok(T value, string message = "") => new(true, value, message);

    public static OperationResult<T> NotSupported(string message) => new(false, default, message);

    public static OperationResult<T> Failed(string message) => new(false, default, message);
}
