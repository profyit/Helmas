using System.Text;
using FieldEventManagement.Backend.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace FieldEventManagement.Backend.Tests;

[Trait("TestType", "Unit")]
public sealed class ExceptionHandlingTests
{
    [Fact]
    public async Task BodyLimitRejectionPreservesStatusAndHidesRequestDetails()
    {
        await using var services = new ServiceCollection().AddLogging().AddProblemDetails().BuildServiceProvider();
        using var body = new MemoryStream();
        var context = new DefaultHttpContext { RequestServices = services };
        context.Request.Headers.Accept = "application/json";
        context.Response.Body = body;
        var handler = new UnexpectedExceptionHandler(NullLogger<UnexpectedExceptionHandler>.Instance, services.GetRequiredService<IProblemDetailsService>());
        Assert.True(await handler.TryHandleAsync(context, new BadHttpRequestException("private-request-detail", StatusCodes.Status413PayloadTooLarge), CancellationToken.None));
        Assert.Equal(StatusCodes.Status413PayloadTooLarge, context.Response.StatusCode);
        Assert.DoesNotContain("private-request-detail", Encoding.UTF8.GetString(body.ToArray()));
    }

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
