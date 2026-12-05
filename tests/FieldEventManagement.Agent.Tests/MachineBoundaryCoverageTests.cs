using System.Net;
using System.Net.Http.Json;
using FieldEventManagement.Agent.Authentication;
using FieldEventManagement.Agent.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using OpenIddict.Abstractions;
using OpenIddict.Client;

namespace FieldEventManagement.Agent.Tests;

[Trait("TestType", "Component")]
public sealed class MachineBoundaryCoverageTests
{
    [Theory]
    [InlineData(10, 2, 6)]
    [InlineData(600, 560, 20)]
    public async Task RenewalUsesTheSmallerOfConfiguredSkewAndHalfTheTokenLifetime(int lifetime, int beforeRenewal, int untilRenewal)
    {
        await using var factory = new AgentTestApplication();
        using var host = factory.CreateClient();
        var clock = new RenewalClock();
        factory.TokenResponse = (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(new { access_token = "renewal-token-" + factory.TokenRequests, token_type = "Bearer", expires_in = factory.TokenRequests == 1 ? lifetime : 3600 })
        });
        using var cache = new MachineTokenCache(factory.Services.GetRequiredService<OpenIddictClientService>(),
            Options.Create(new MachineAuthenticationOptions { RenewalSkew = TimeSpan.FromSeconds(30) }), clock);
        Assert.Equal("renewal-token-1", await cache.GetAsync(CancellationToken.None));
        clock.Advance(TimeSpan.FromSeconds(beforeRenewal));
        Assert.Equal("renewal-token-1", await cache.GetAsync(CancellationToken.None));
        Assert.Equal(1, factory.TokenRequests);
        clock.Advance(TimeSpan.FromSeconds(untilRenewal));
        Assert.Equal("renewal-token-2", await cache.GetAsync(CancellationToken.None));
        Assert.Equal(2, factory.TokenRequests);
    }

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

    private sealed class RenewalClock : TimeProvider
    {
        private DateTimeOffset now = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => now;
        public void Advance(TimeSpan duration) => now += duration;
    }
}
