namespace Hrms.Models.Common;

public class ApiResponse<T>
{
    public bool Success { get; init; }
    public string? Message { get; init; }
    public T? Data { get; init; }
    public IReadOnlyList<string>? Errors { get; init; }
    public IReadOnlyDictionary<string, string[]>? FieldErrors { get; init; }

    public static ApiResponse<T> Ok(T data, string? message = null) =>
        new() { Success = true, Data = data, Message = message };

    public static ApiResponse<T> Fail(string message, IReadOnlyList<string>? errors = null) =>
        new() { Success = false, Message = message, Errors = errors };

    public static ApiResponse<T> Fail(IReadOnlyList<string> errors) =>
        new() { Success = false, Message = "Validation failed.", Errors = errors };

    public static ApiResponse<T> Fail(string message, IEnumerable<KeyValuePair<string, string[]>> fieldErrors)
    {
        var map = fieldErrors.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.OrdinalIgnoreCase);
        return new()
        {
            Success = false,
            Message = message,
            FieldErrors = map,
            Errors = map.SelectMany(pair => pair.Value).ToList()
        };
    }
}

public class ApiResponse : ApiResponse<object>
{
    public static ApiResponse Ok(string? message = null) =>
        new() { Success = true, Message = message };

    public new static ApiResponse Fail(string message, IReadOnlyList<string>? errors = null) =>
        new() { Success = false, Message = message, Errors = errors };
}
