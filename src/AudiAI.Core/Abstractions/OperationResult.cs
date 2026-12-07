namespace AudiAI.Core.Abstractions;

/// <summary>Outcome of an operation that is allowed to fail without throwing.</summary>
public readonly record struct OperationResult(bool Success, string Message)
{
    public static OperationResult Ok(string message = "") => new(true, message);

    public static OperationResult NotSupported(string message) => new(false, message);

    public static OperationResult Failed(string message) => new(false, message);
}
