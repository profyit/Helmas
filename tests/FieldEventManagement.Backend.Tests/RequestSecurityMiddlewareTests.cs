using FieldEventManagement.Backend.Authentication;
using FieldEventManagement.Backend.Features.Ingestion;
using FieldEventManagement.Backend.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace FieldEventManagement.Backend.Tests;

[Trait("TestType", "Unit")]
public sealed class RequestSecurityMiddlewareTests
{
    [Theory]
    [InlineData("/api/v1/ingestion/events", 80)]
    [InlineData("/api/v1/events/event-one/commands", 80)]
    [InlineData("/connect/token", 40)]
    [InlineData("/api/v1/account/login", 40)]
    [InlineData("/api/v1/push/enroll", 40)]
    public async Task RoutePolicyUsesItsOwnConfiguredLimitAndRejectsAnOversizedBody(string path, long maximum)
    {
        await using var services = Services();
        var context = new DefaultHttpContext { RequestServices = services };
        context.Request.Path = path;
        context.Request.ContentLength = maximum + 1;
        var feature = new BodySizeFeature();
        context.Features.Set<IHttpMaxRequestBodySizeFeature>(feature);
        var calls = 0;
        var middleware = new BackendRequestLimitsMiddleware(_ => { calls++; return Task.CompletedTask; });
        await middleware.InvokeAsync(context);
        Assert.Equal(StatusCodes.Status413PayloadTooLarge, context.Response.StatusCode);
        Assert.Equal(0, calls);
        Assert.Equal(999, feature.MaxRequestBodySize);
    }

    [Theory]
    [InlineData(80L)]
    [InlineData(null)]
    public async Task ExactLimitAndChunkedBodiesReceiveTheServerFeatureLimitBeforeTheEndpoint(long? contentLength)
    {
        await using var services = Services();
        var context = new DefaultHttpContext { RequestServices = services };
        context.Request.Path = "/api/v1/events/event-one/commands";
        context.Request.ContentLength = contentLength;
        var feature = new BodySizeFeature();
        context.Features.Set<IHttpMaxRequestBodySizeFeature>(feature);
        var calls = 0;
        await new BackendRequestLimitsMiddleware(_ => { calls++; Assert.Equal(80, feature.MaxRequestBodySize); return Task.CompletedTask; }).InvokeAsync(context);
        Assert.Equal(1, calls);
        Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
    }

    [Theory]
    [InlineData("/api/v1/events-extra", false)]
    [InlineData("/health/ready", false)]
    [InlineData("/api/v1/events", true)]
    public async Task UnrelatedRoutesAndReadOnlyFeaturesAreNotOverwritten(string path, bool readOnly)
    {
        await using var services = Services();
        var context = new DefaultHttpContext { RequestServices = services };
        context.Request.Path = path;
        var feature = new BodySizeFeature { IsReadOnly = readOnly };
        context.Features.Set<IHttpMaxRequestBodySizeFeature>(feature);
        var calls = 0;
        await new BackendRequestLimitsMiddleware(_ => { calls++; return Task.CompletedTask; }).InvokeAsync(context);
        Assert.Equal(1, calls);
        Assert.Equal(999, feature.MaxRequestBodySize);
    }

    [Theory]
    [InlineData("/hubs/events/negotiate", "https://client.tests.localhost", true)]
    [InlineData("/hubs/events", "https://unapproved.invalid", false)]
    [InlineData("/hubs/events", null, true)]
    [InlineData("/api/v1/events", "https://unapproved.invalid", true)]
    public async Task HubOriginChecksPreserveNonbrowserAndOtherRouteBehavior(string path, string? origin, bool allowed)
    {
        await using var services = Services();
        var context = new DefaultHttpContext { RequestServices = services };
        context.Request.Path = path;
        if (origin is not null) context.Request.Headers.Origin = origin;
        var calls = 0;
        await new HubOriginMiddleware(_ => { calls++; return Task.CompletedTask; }).InvokeAsync(context);
        Assert.Equal(allowed ? 1 : 0, calls);
        Assert.Equal(allowed ? StatusCodes.Status200OK : StatusCodes.Status403Forbidden, context.Response.StatusCode);
    }

    private static ServiceProvider Services() => new ServiceCollection()
        .AddSingleton(Options.Create(new IngestionOptions { MaxBodyBytes = 80 }))
        .AddSingleton(Options.Create(new AuthenticationOptions { MaxRequestBodyBytes = 40 }))
        .AddSingleton(Options.Create(new BackendOptions { AllowedOrigins = ["https://client.tests.localhost"] }))
        .BuildServiceProvider();
    private sealed class BodySizeFeature : IHttpMaxRequestBodySizeFeature
    {
        public bool IsReadOnly { get; init; }
        public long? MaxRequestBodySize { get; set; } = 999;
    }
}
