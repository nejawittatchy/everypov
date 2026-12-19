namespace EveryPOV.Application.Common;

public sealed record ApiError(string Code, string Message, IReadOnlyDictionary<string, string[]>? Details = null);

public sealed record ApiResponse<T>(bool Success, T? Data = default, ApiError? Error = null, string? TraceId = null)
{
    public static ApiResponse<T> Ok(T data, string? traceId = null) =>
        new(true, data, null, traceId);

    public static ApiResponse<T> Fail(string code, string message, IReadOnlyDictionary<string, string[]>? details = null, string? traceId = null) =>
        new(false, default, new ApiError(code, message, details), traceId);
}

public sealed record CursorPage<T>(
    IReadOnlyList<T> Items,
    string? NextCursor,
    bool HasMore
);
