using FluentValidation;
using Kunuz.Application.Common.Exceptions;
using Kunuz.Domain.Exceptions;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;

namespace Kunuz.Api.Common;

public sealed class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        if (exception is OperationCanceledException && context.RequestAborted.IsCancellationRequested)
        {
            context.Response.StatusCode = StatusCodes.Status499ClientClosedRequest;
            return true;
        }

        var (status, body) = Map(exception);

        if (status >= StatusCodes.Status500InternalServerError)
            logger.LogError(exception, "Unhandled exception for {Method} {Path}",
                context.Request.Method, context.Request.Path);

        context.Response.StatusCode = status;
        await context.Response.WriteAsJsonAsync(body, ct);
        return true;
    }

    private static (int Status, ApiErrorResponse Body) Map(Exception exception) => exception switch
    {
        NotFoundException e => (StatusCodes.Status404NotFound, ApiResponse.Fail("NOT_FOUND", e.Message)),
        ConflictException e => (StatusCodes.Status409Conflict, ApiResponse.Fail(e.Code, e.Message)),
        FileTooLargeException e => (StatusCodes.Status413PayloadTooLarge, ApiResponse.Fail("PAYLOAD_TOO_LARGE", e.Message)),
        StorageUnavailableException => (StatusCodes.Status503ServiceUnavailable,
            ApiResponse.Fail("STORAGE_UNAVAILABLE", "Image uploads are unavailable right now. Please try again later.")),
        InvalidStatusTransitionException e => (StatusCodes.Status409Conflict, ApiResponse.Fail(e.Code, e.Message)),
        DomainException e => (StatusCodes.Status400BadRequest, ApiResponse.Fail(e.Code, e.Message)),
        ValidationException e => (StatusCodes.Status400BadRequest,
            ApiResponse.Fail("VALIDATION_ERROR", e.Errors.FirstOrDefault()?.ErrorMessage ?? e.Message)),
        DbUpdateConcurrencyException => (StatusCodes.Status409Conflict,
            ApiResponse.Fail("CONFLICT", "This record was changed by someone else. Reload and try again.")),
        BadHttpRequestException e => (e.StatusCode, ApiResponse.FromStatusCode(e.StatusCode)),
        // Never leak internals: details go to the log only.
        _ => (StatusCodes.Status500InternalServerError,
            ApiResponse.FromStatusCode(StatusCodes.Status500InternalServerError)),
    };
}
