using FieldEventManagement.Agent.Configuration;
using FieldEventManagement.Agent.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace FieldEventManagement.Agent.Tests;

[Trait("TestType", "Unit")]
public sealed class SourceRequestLimitsTests
{
    [Fact]
    public async Task HostWithoutABodySizeFeatureStillRunsTheSourcePipeline()
    {
        await using var services = new ServiceCollection().AddSingleton(Options.Create(new DeliveryOptions { MaxBodyBytes = 40 })).BuildServiceProvider();
        var context = new DefaultHttpContext { RequestServices = services };
        context.Request.Path = "/api/v1/source/events";
        var calls = 0;
        await new SourceRequestLimitsMiddleware(_ => { calls++; return Task.CompletedTask; }).InvokeAsync(context);
        Assert.Equal(1, calls);
        Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
        Assert.Null(context.Features.Get<IHttpMaxRequestBodySizeFeature>());
    }

    [Theory]
    [InlineData("/api/v1/source/events", 41L, false, false, 999)]
    [InlineData("/api/v1/source/events", 40L, false, true, 40)]
    [InlineData("/api/v1/source/auth", null, false, true, 40)]
    [InlineData("/api/v1/source/events", null, true, true, 999)]
    [InlineData("/api/v1/source-extra", 999L, false, true, 999)]
    public async Task SourceBoundaryEnforcesConfiguredLengthAndChunkedLimitsWithoutChangingOtherRoutes(
        string path, long? length, bool readOnly, bool allowed, long expectedLimit)
    {
        await using var services = new ServiceCollection().AddSingleton(Options.Create(new DeliveryOptions { MaxBodyBytes = 40 })).BuildServiceProvider();
        var context = new DefaultHttpContext { RequestServices = services };
        context.Request.Path = path;
        context.Request.ContentLength = length;
        var feature = new BodySizeFeature { IsReadOnly = readOnly };
        context.Features.Set<IHttpMaxRequestBodySizeFeature>(feature);
        var calls = 0;
        await new SourceRequestLimitsMiddleware(_ => { calls++; return Task.CompletedTask; }).InvokeAsync(context);
        Assert.Equal(allowed ? 1 : 0, calls);
        Assert.Equal(allowed ? StatusCodes.Status200OK : StatusCodes.Status413PayloadTooLarge, context.Response.StatusCode);
        Assert.Equal(expectedLimit, feature.MaxRequestBodySize);
    }

    private sealed class BodySizeFeature : IHttpMaxRequestBodySizeFeature
    {
        public bool IsReadOnly { get; init; }
        public long? MaxRequestBodySize { get; set; } = 999;
    }
}
