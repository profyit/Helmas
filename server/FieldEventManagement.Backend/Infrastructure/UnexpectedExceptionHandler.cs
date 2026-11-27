using System.Diagnostics;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace FieldEventManagement.Backend.Infrastructure;

public sealed partial class UnexpectedExceptionHandler(ILogger<UnexpectedExceptionHandler> logger, IProblemDetailsService problems) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception,
        CancellationToken cancellationToken)
    {
        LogUnexpected(logger, Activity.Current?.TraceId.ToString() ?? httpContext.TraceIdentifier, exception.GetType().Name);
        httpContext.Response.StatusCode = StatusCodes.Status500InternalServerError;
        var written = await problems.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = new ProblemDetails { Status = StatusCodes.Status500InternalServerError, Title = "An unexpected error occurred." }
        });
        if (!written)
        {
            httpContext.Response.ContentType = "text/plain";
            await httpContext.Response.WriteAsync("An unexpected error occurred.", cancellationToken);
        }
        return true;
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Unhandled request failure {CorrelationId} ({ExceptionType})")]
    private static partial void LogUnexpected(ILogger logger, string correlationId, string exceptionType);
}
