using System.Diagnostics;
using System.Text.Json;
using FieldEventManagement.Backend.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace FieldEventManagement.Backend.Tests;

[Trait("TestType", "Component")]
public sealed class DiagnosticsBranchTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UnexpectedErrorsUseTheActiveTraceOrRequestIdAndKeepPrivateDetailsOutOfTheResponse(bool traced)
    {
        var previous = Activity.Current;
        Activity.Current = null;
        try
        {
            using var activity = new Activity("diagnostic-branch");
            if (traced)
            {
                activity.SetIdFormat(ActivityIdFormat.W3C);
                activity.Start();
            }
            var builder = WebApplication.CreateBuilder();
            builder.AddRequestDiagnostics();
            await using var app = builder.Build();
            await using var scope = app.Services.CreateAsyncScope();
            using var body = new MemoryStream();
            var context = new DefaultHttpContext { RequestServices = scope.ServiceProvider, TraceIdentifier = "request-correlation" };
            context.Request.Headers.Accept = "application/problem+json";
            context.Response.Body = body;
            var handler = Assert.Single(app.Services.GetServices<IExceptionHandler>());
            Assert.True(await handler.TryHandleAsync(context, new InvalidOperationException("private-error-detail"), CancellationToken.None));
            Assert.Equal(StatusCodes.Status500InternalServerError, context.Response.StatusCode);
            body.Position = 0;
            using var json = await JsonDocument.ParseAsync(body, cancellationToken: CancellationToken.None);
            Assert.Equal(traced ? activity.TraceId.ToString() : "request-correlation", json.RootElement.GetProperty("correlationId").GetString());
            Assert.Equal("An unexpected error occurred.", json.RootElement.GetProperty("title").GetString());
            Assert.DoesNotContain("private-error-detail", json.RootElement.GetRawText(), StringComparison.Ordinal);
        }
        finally { Activity.Current = previous; }
    }
}
