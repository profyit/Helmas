using FieldEventManagement.Backend.Features.Ingestion;
using FieldEventManagement.Backend.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace FieldEventManagement.Backend.Tests;

[Trait("TestType", "Component")]
public sealed class BackendRequestLimitsTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ChunkedRequestsContinueWhenTheHostCannotChangeItsBodyLimit(bool missingFeature)
    {
        await using var services = new ServiceCollection()
            .AddSingleton(Options.Create(new IngestionOptions { MaxBodyBytes = 128 }))
            .AddSingleton(Options.Create(new FieldEventManagement.Backend.Authentication.AuthenticationOptions { MaxRequestBodyBytes = 64 }))
            .BuildServiceProvider();
        var context = new DefaultHttpContext { RequestServices = services };
        context.Request.Path = "/api/v1/ingestion/events";
        var feature = new BodySizeFeature { IsReadOnly = true, MaxRequestBodySize = 999 };
        if (!missingFeature) context.Features.Set<IHttpMaxRequestBodySizeFeature>(feature);
        var calls = 0;
        await new BackendRequestLimitsMiddleware(_ => { calls++; return Task.CompletedTask; }).InvokeAsync(context);
        Assert.Equal(1, calls);
        Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
        Assert.Equal(999, feature.MaxRequestBodySize);
    }

    [Theory]
    [InlineData("/api/v1/ingestion/events", 128)]
    [InlineData("/api/v1/events/id/commands", 128)]
    [InlineData("/connect/token", 64)]
    [InlineData("/api/v1/account/login", 64)]
    [InlineData("/api/v1/push/subscriptions", 64)]
    [InlineData("/health/live", null)]
    [InlineData("/api/v1/events-extra", null)]
    public async Task RouteLimitsPreserveBoundaryAndRejectOversizedBodies(string path, int? maximum)
    {
        await using var services = new ServiceCollection()
            .AddSingleton(Options.Create(new IngestionOptions { MaxBodyBytes = 128 }))
            .AddSingleton(Options.Create(new FieldEventManagement.Backend.Authentication.AuthenticationOptions { MaxRequestBodyBytes = 64 }))
            .BuildServiceProvider();
        foreach (var oversized in new[] { false, true })
        {
            var invoked = false;
            var middleware = new BackendRequestLimitsMiddleware(_ => { invoked = true; return Task.CompletedTask; });
            var context = new DefaultHttpContext { RequestServices = services };
            context.Request.Path = path;
            context.Request.ContentLength = (maximum ?? 1024) + (oversized ? 1 : 0);
            var feature = new BodySizeFeature();
            context.Features.Set<IHttpMaxRequestBodySizeFeature>(feature);
            await middleware.InvokeAsync(context);
            var rejected = maximum.HasValue && oversized;
            Assert.Equal(!rejected, invoked);
            Assert.Equal(rejected ? StatusCodes.Status413PayloadTooLarge : StatusCodes.Status200OK, context.Response.StatusCode);
            Assert.Equal(rejected ? null : (long?)maximum, feature.MaxRequestBodySize);
        }
    }

    private sealed class BodySizeFeature : IHttpMaxRequestBodySizeFeature
    {
        public bool IsReadOnly { get; init; }
        public long? MaxRequestBodySize { get; set; }
    }
}
