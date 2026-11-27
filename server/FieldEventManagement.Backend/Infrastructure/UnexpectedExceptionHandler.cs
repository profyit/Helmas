using System.Diagnostics;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace FieldEventManagement.Backend.Infrastructure;

public sealed partial class UnexpectedExceptionHandler(ILogger<UnexpectedExceptionHandler> logger, IProblemDetailsService problems) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception,
        CancellationToken cancellationToken)
    {
        if (exception is not BadHttpRequestException)
            LogUnexpected(logger, Activity.Current?.TraceId.ToString() ?? httpContext.TraceIdentifier, exception.GetType().Name);
        httpContext.Response.StatusCode = exception is BadHttpRequestException badRequest ? badRequest.StatusCode : StatusCodes.Status500InternalServerError;
        var title = exception is BadHttpRequestException ? "The request was rejected." : "An unexpected error occurred.";
        var written = await problems.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = new ProblemDetails { Status = httpContext.Response.StatusCode, Title = title }
        });
        if (!written)
        {
            httpContext.Response.ContentType = "text/plain";
            await httpContext.Response.WriteAsync(title, cancellationToken);
        }
        return true;
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Unhandled request failure {CorrelationId} ({ExceptionType})")]
    private static partial void LogUnexpected(ILogger logger, string correlationId, string exceptionType);
}
