using ClaimsAssist.Application.Common;
using ClaimsAssist.Domain.Common;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace ClaimsAssist.Api.Http;

/// <summary>The one place that turns exceptions into problem details (rule 5). Unknown errors: 500 without details.</summary>
public sealed partial class ProblemMapping(IProblemDetailsService problems, ILogger<ProblemMapping> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(httpContext);
        ArgumentNullException.ThrowIfNull(exception);
        var (status, title, detail) = exception switch
        {
            NotFoundException e => (StatusCodes.Status404NotFound, "Not found", e.Message),
            InvalidTransitionException e => (StatusCodes.Status409Conflict, "Invalid transition", e.Message),
            ConcurrencyConflictException e => (StatusCodes.Status409Conflict, "Conflict", e.Message),
            DomainValidationException e => (StatusCodes.Status422UnprocessableEntity, "Validation failed", e.Message),
            UploadRejectedException e => (e.StatusCode, "Upload rejected", e.Message),
            BadHttpRequestException e => (e.StatusCode, "Bad request", e.StatusCode == StatusCodes.Status413PayloadTooLarge
                ? "the request is too large" : "the request could not be read"),
            _ => (StatusCodes.Status500InternalServerError, "Unexpected error", null),
        };
        if (status == StatusCodes.Status500InternalServerError)
        {
            LogUnhandled(logger, exception, httpContext.TraceIdentifier);
        }
        httpContext.Response.StatusCode = status;
        return await problems.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = new ProblemDetails { Status = status, Title = title, Detail = detail },
        });
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Unhandled exception (trace {TraceId})")]
    private static partial void LogUnhandled(ILogger logger, Exception exception, string traceId);
}
