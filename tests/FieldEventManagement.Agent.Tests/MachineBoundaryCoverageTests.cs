using System.Net;
using System.Net.Http.Json;
using FieldEventManagement.Agent.Authentication;
using FieldEventManagement.Agent.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using OpenIddict.Abstractions;

namespace FieldEventManagement.Agent.Tests;

[Trait("TestType", "Component")]
public sealed class MachineBoundaryCoverageTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MissingOrExpiredTokenLifetimeCannotEnterTheCache(bool expired)
    {
        await using var factory = new AgentTestApplication();
        using var host = factory.CreateClient();
        factory.TokenResponse = (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = expired ? JsonContent.Create(new { access_token = "unusable-token", token_type = "Bearer", expires_in = 0 })
                : JsonContent.Create(new { access_token = "unusable-token", token_type = "Bearer" })
        });
        var cache = factory.Services.GetRequiredService<MachineTokenCache>();
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => cache.GetAsync(CancellationToken.None));
        Assert.Contains("usable machine access token", error.Message, StringComparison.Ordinal);
        factory.TokenResponse = null;
        Assert.Equal("fixture-token-2", await cache.GetAsync(CancellationToken.None));
        Assert.Equal(2, factory.TokenRequests);
    }

    [Fact]
    public async Task CallerCancellationDuringAProtocolFailureReleasesTheCacheGate()
    {
        await using var factory = new AgentTestApplication();
        using var host = factory.CreateClient();
        using var cancellation = new CancellationTokenSource();
        factory.TokenResponse = (_, _) =>
        {
            cancellation.Cancel();
            return Task.FromException<HttpResponseMessage>(new OpenIddictExceptions.ProtocolException("Controlled cancellation.", "temporarily_unavailable"));
        };
        var cache = factory.Services.GetRequiredService<MachineTokenCache>();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => cache.GetAsync(cancellation.Token));
        factory.TokenResponse = null;
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        Assert.Equal("fixture-token-2", await cache.GetAsync(deadline.Token));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("http://backend.tests.localhost/events")]
    [InlineData("https://foreign.tests.localhost/events")]
    [InlineData("https://backend.tests.localhost:444/events")]
    public async Task BearerCredentialsNeverLeaveTheConfiguredHttpsAuthority(string? target)
    {
        await using var factory = new AgentTestApplication();
        using var host = factory.CreateClient();
        using var terminal = new UnexpectedNetwork();
        using var handler = new MachineBearerHandler(factory.Services.GetRequiredService<MachineTokenCache>(),
            factory.Services.GetRequiredService<IOptions<DeliveryOptions>>())
        { InnerHandler = terminal };
        using var invoker = new HttpMessageInvoker(handler, disposeHandler: false);
        using var request = new HttpRequestMessage(HttpMethod.Get, target);
        await Assert.ThrowsAsync<InvalidOperationException>(() => invoker.SendAsync(request, CancellationToken.None));
        Assert.Null(request.Headers.Authorization);
        Assert.Equal(0, factory.TokenRequests);
        Assert.Equal(0, terminal.Calls);
    }

    private sealed class UnexpectedNetwork : HttpMessageHandler
    {
        public int Calls { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            throw new InvalidOperationException("Untrusted origins must be rejected before network access.");
        }
    }
}
