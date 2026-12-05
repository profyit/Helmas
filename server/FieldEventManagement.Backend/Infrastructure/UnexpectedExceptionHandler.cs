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
        var problem = ProblemFor(exception);
        httpContext.Response.StatusCode = problem.Status!.Value;
        var written = await problems.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem
        });
        if (!written)
        {
            httpContext.Response.ContentType = "text/plain";
            await httpContext.Response.WriteAsync(problem.Title!, cancellationToken);
        }
        return true;
    }

    private static ProblemDetails ProblemFor(Exception exception) => exception is BadHttpRequestException badRequest
        ? new ProblemDetails { Status = badRequest.StatusCode, Title = "The request was rejected." }
        : new ProblemDetails { Status = StatusCodes.Status500InternalServerError, Title = "An unexpected error occurred." };

    [LoggerMessage(Level = LogLevel.Error, Message = "Unhandled request failure {CorrelationId} ({ExceptionType})")]
    private static partial void LogUnexpected(ILogger logger, string correlationId, string exceptionType);
}
