namespace Kunuz.Api.Common;

/// <summary>{ "success": true, "data": ... }</summary>
public sealed record ApiResponse<T>(T Data)
{
    public bool Success => true;
}

/// <summary>{ "success": false, "error": { "code": "...", "message": "..." } }</summary>
public sealed record ApiErrorResponse(ApiError Error)
{
    public bool Success => false;
}

public sealed record ApiError(string Code, string Message);

public static class ApiResponse
{
    public static ApiResponse<T> Ok<T>(T data) => new(data);

    public static ApiErrorResponse Fail(string code, string message) => new(new ApiError(code, message));

    /// <summary>For errors raised by the framework itself (unknown route, wrong method, ...).</summary>
    public static ApiErrorResponse FromStatusCode(int statusCode) => statusCode switch
    {
        StatusCodes.Status401Unauthorized => Fail("UNAUTHORIZED", "Authentication is required."),
        StatusCodes.Status403Forbidden => Fail("FORBIDDEN", "You are not allowed to do this."),
        StatusCodes.Status404NotFound => Fail("NOT_FOUND", "The requested resource was not found."),
        StatusCodes.Status405MethodNotAllowed => Fail("METHOD_NOT_ALLOWED", "This method is not supported here."),
        StatusCodes.Status413PayloadTooLarge => Fail("PAYLOAD_TOO_LARGE", "The request is too large."),
        StatusCodes.Status415UnsupportedMediaType => Fail("UNSUPPORTED_MEDIA_TYPE", "Unsupported content type."),
        StatusCodes.Status429TooManyRequests => Fail("RATE_LIMITED", "Too many requests. Please try again shortly."),
        >= 500 => Fail("INTERNAL_ERROR", "Something went wrong. Please try again."),
        _ => Fail("BAD_REQUEST", "The request is invalid."),
    };
}
