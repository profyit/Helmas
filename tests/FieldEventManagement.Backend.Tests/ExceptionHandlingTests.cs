using System.Text;
using FieldEventManagement.Backend.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace FieldEventManagement.Backend.Tests;

public sealed class ExceptionHandlingTests
{
    [Theory]
    [InlineData("application/json")]
    [InlineData("application/xml")]
    public async Task UnexpectedErrorsAreHandledWithoutDisclosingDetails(string accept)
    {
        await using var services = new ServiceCollection().AddLogging().AddProblemDetails().BuildServiceProvider();
        using var body = new MemoryStream();
        var context = new DefaultHttpContext { RequestServices = services };
        context.Request.Headers.Accept = accept;
        context.Response.Body = body;
        var handler = new UnexpectedExceptionHandler(NullLogger<UnexpectedExceptionHandler>.Instance,
            services.GetRequiredService<IProblemDetailsService>());
        Assert.True(await handler.TryHandleAsync(context, new InvalidOperationException("private-exception-detail"), CancellationToken.None));
        Assert.Equal(StatusCodes.Status500InternalServerError, context.Response.StatusCode);
        var content = Encoding.UTF8.GetString(body.ToArray());
        Assert.Contains("An unexpected error occurred.", content);
        Assert.DoesNotContain("private-exception-detail", content);
    }
}
