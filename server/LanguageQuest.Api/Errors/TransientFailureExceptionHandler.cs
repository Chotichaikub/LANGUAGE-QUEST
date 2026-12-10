using System.Data.Common;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;

namespace LanguageQuest.Api.Errors;

/// <summary>
/// API failure handling (Phase 8B, handoff §15): when the database or another dependency is down or times out,
/// answer <c>503 service_unavailable</c> with Retry-After instead of a generic 500, so the client knows the
/// request can be tried again (Unity retries GETs once; the player retries actions). Nothing about the
/// exception is returned; it is logged. Any other exception stays a plain 500 problem without details.
/// </summary>
public sealed partial class TransientFailureExceptionHandler(
    IProblemDetailsService problemDetails,
    ILogger<TransientFailureExceptionHandler> logger) : IExceptionHandler
{
    public const string Code = "service_unavailable";
    public const int RetryAfterSeconds = 5;

    public static bool IsTransient(Exception exception) => exception switch
    {
        DbException or TimeoutException or RetryLimitExceededException => true,
        _ when exception.InnerException is not null => IsTransient(exception.InnerException),
        _ => false,
    };

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (!IsTransient(exception)) return false;

        LogTransient(logger, httpContext.Request.Method, httpContext.Request.Path, exception);
        httpContext.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        httpContext.Response.Headers.RetryAfter = RetryAfterSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails =
            {
                Status = StatusCodes.Status503ServiceUnavailable,
                Title = "The service is temporarily unavailable. Please try again shortly.",
                Extensions = { ["code"] = Code },
            },
        }).ConfigureAwait(false);
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Transient failure on {Method} {Path}; answered 503.")]
    private static partial void LogTransient(ILogger logger, string method, PathString path, Exception exception);
}
