namespace SupplyIQ.API.Common;

/// <summary>
/// Lightweight result wrapper for clean service-to-controller communication
/// with explicit HTTP status codes (200, 201, 400, 401, 403, 409) and zero exception-driven flow.
/// </summary>
public class ServiceResult<T>
{
    public bool Succeeded { get; private set; }
    public int StatusCode { get; private set; }
    public T? Data { get; private set; }
    public string? ErrorMessage { get; private set; }
    public IReadOnlyList<string> Errors { get; private set; } = Array.Empty<string>();

    public static ServiceResult<T> Success(T data, int statusCode = 200) => new()
    {
        Succeeded = true,
        StatusCode = statusCode,
        Data = data
    };

    public static ServiceResult<T> Failure(string errorMessage, int statusCode = 400, IEnumerable<string>? errors = null) => new()
    {
        Succeeded = false,
        StatusCode = statusCode,
        ErrorMessage = errorMessage,
        Errors = errors?.ToList() ?? new List<string> { errorMessage }
    };
}
