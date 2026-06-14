namespace Minerva.Core.Models;

public class OperationResult
{
    public bool Success { get; init; }
    public string? Error { get; init; }
    public string? Output { get; init; }

    public static OperationResult Ok(string? output = null) =>
        new() { Success = true, Output = output };

    public static OperationResult Fail(string error) =>
        new() { Success = false, Error = error };
}

public class OperationResult<T> : OperationResult
{
    public T? Data { get; init; }

    public static OperationResult<T> Ok(T data, string? output = null) =>
        new() { Success = true, Data = data, Output = output };

    public new static OperationResult<T> Fail(string error) =>
        new() { Success = false, Error = error };
}
