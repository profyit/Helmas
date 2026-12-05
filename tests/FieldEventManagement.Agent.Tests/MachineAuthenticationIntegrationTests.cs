using System.Net;
using FieldEventManagement.Agent.Authentication;
using FieldEventManagement.Agent.Delivery;
using FieldEventManagement.Contracts;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Http;

namespace FieldEventManagement.Agent.Tests;

[Trait("Category", "Integration")]
[Trait("TestType", "Integration")]
public sealed class MachineAuthenticationIntegrationTests
{
    [Fact]
    public async Task ConcurrentRestAndGrpcCallsShareOneTokenAndRenewBeforeExpiry()
    {
        await using var factory = new MachineFactory();
        using var hostClient = factory.CreateClient();
        var tokens = factory.Services.GetRequiredService<MachineTokenCache>();
        var results = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => tokens.GetAsync(CancellationToken.None)));
        Assert.All(results, token => Assert.Equal(results[0], token));
        Assert.Equal(1, factory.TokenRequests);
        using var backend = factory.Services.GetRequiredService<IHttpClientFactory>().CreateClient("Backend");
        using var response = await backend.GetAsync("/api/v1/auth/probes/machine", CancellationToken.None);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var grpc = factory.Services.GetRequiredService<Grpc.Health.V1.Health.HealthClient>();
        var health = await grpc.CheckAsync(new Grpc.Health.V1.HealthCheckRequest(), deadline: DateTime.UtcNow.AddSeconds(10), cancellationToken: CancellationToken.None);
        Assert.Equal(Grpc.Health.V1.HealthCheckResponse.Types.ServingStatus.Serving, health.Status);
        Assert.Equal(1, factory.TokenRequests);
        factory.Clock.Advance(TimeSpan.FromMinutes(9) + TimeSpan.FromSeconds(40));
        await tokens.GetAsync(CancellationToken.None);
        Assert.Equal(2, factory.TokenRequests);
        using var renewed = await backend.GetAsync("/api/v1/auth/probes/machine", CancellationToken.None);
        Assert.Equal(HttpStatusCode.NoContent, renewed.StatusCode);
    }

    [Fact]
    public async Task RenewedMachineTokenDeliversAndDeduplicatesThroughRealRestAndGrpcIngestion()
    {
        await using var factory = new MachineFactory();
        using var host = factory.CreateClient();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        await using var scope = factory.Services.CreateAsyncScope();
        var rest = scope.ServiceProvider.GetRequiredService<RestEventTransport>();
        var grpc = scope.ServiceProvider.GetRequiredService<GrpcEventTransport>();
        var payload = new EventPayload
        {
            SchemaVersion = 1,
            SourceId = Environment.GetEnvironmentVariable("DEMO_SOURCE_ID") ?? throw new InvalidOperationException("Machine ingestion tests require DEMO_SOURCE_ID."),
            ExternalEventId = Guid.NewGuid().ToString(),
            Type = "renewed-machine-ingestion",
            Title = "Renewed machine integration fixture",
            Priority = EventPriority.Normal,
            OccurredAtUtc = "2026-11-28T10:00:00Z"
        };
        var envelope = new DeliveryEnvelope(Guid.CreateVersion7(), payload, CanonicalPayload.Hash(CanonicalPayload.Serialize(payload)));
        var first = await rest.DeliverAsync(envelope, deadline.Token);
        Assert.Equal(DeliveryDisposition.Delivered, first.Disposition);
        Assert.Equal(1, factory.TokenRequests);
        factory.Clock.Advance(TimeSpan.FromMinutes(9) + TimeSpan.FromSeconds(40));
        var duplicate = await grpc.DeliverAsync(envelope, deadline.Token);
        Assert.Equal(DeliveryDisposition.Delivered, duplicate.Disposition);
        Assert.Equal(2, factory.TokenRequests);
        var nextPayload = payload with { ExternalEventId = Guid.NewGuid().ToString() };
        var next = new DeliveryEnvelope(Guid.CreateVersion7(), nextPayload, CanonicalPayload.Hash(CanonicalPayload.Serialize(nextPayload)));
        Assert.Equal(DeliveryDisposition.Delivered, (await grpc.DeliverAsync(next, deadline.Token)).Disposition);
        Assert.Equal(DeliveryDisposition.Delivered, (await rest.DeliverAsync(next, deadline.Token)).Disposition);
        Assert.Equal(2, factory.TokenRequests);
    }

    [Fact]
    public async Task InvalidClientSecretFailsAndBackendOriginCannotLeakCredentials()
    {
        await using var factory = new MachineFactory(invalidSecret: true);
        using var hostClient = factory.CreateClient();
        var tokens = factory.Services.GetRequiredService<MachineTokenCache>();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await Assert.ThrowsAsync<OpenIddict.Abstractions.OpenIddictExceptions.ProtocolException>(() => tokens.GetAsync(timeout.Token));
        Assert.Equal(1, factory.TokenRequests);
        using var backend = factory.Services.GetRequiredService<IHttpClientFactory>().CreateClient("Backend");
        await Assert.ThrowsAsync<InvalidOperationException>(() => backend.GetAsync("https://unapproved.invalid/", CancellationToken.None));
        Assert.Equal(1, factory.TokenRequests);
    }

    [Fact]
    public async Task CancelledIssuerRequestReleasesTheCacheForRealRecovery()
    {
        await using var factory = new MachineFactory(stallFirstRequest: true);
        using var hostClient = factory.CreateClient();
        var tokens = factory.Services.GetRequiredService<MachineTokenCache>();
        using var deadline = new CancellationTokenSource(TimeSpan.FromMilliseconds(500));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => tokens.GetAsync(deadline.Token));
        var recovered = await tokens.GetAsync(CancellationToken.None);
        Assert.False(string.IsNullOrWhiteSpace(recovered));
        Assert.Equal(2, factory.TokenRequests);
    }

    private sealed class MachineFactory(bool invalidSecret = false, bool stallFirstRequest = false) : WebApplicationFactory<Program>
    {
        private readonly string databasePath = Path.Combine(Path.GetTempPath(), $"field-events-machine-{Guid.NewGuid():N}.db");
        private int requests;
        private int stallPending = stallFirstRequest ? 1 : 0;
        public int TokenRequests => Volatile.Read(ref requests);
        public MachineClock Clock { get; } = new();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            static string Required(string key) => Environment.GetEnvironmentVariable(key)
                ?? throw new InvalidOperationException($"Machine integration requires {key} in the test environment.");
            builder.UseEnvironment("Development").ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Delivery:BackendUrl"] = Required("FIELD_EVENTS_BACKEND_URL"),
                ["MachineAuthentication:Issuer"] = Required("MachineAuthentication__Issuer"),
                ["MachineAuthentication:ClientId"] = Required("MachineAuthentication__ClientId"),
                ["MachineAuthentication:ClientSecret"] = invalidSecret ? "incorrect-integration-secret" : Required("MachineAuthentication__ClientSecret"),
                ["AgentDatabase:Provider"] = "2",
                ["ConnectionStrings:AgentDatabase"] = $"Data Source={databasePath};Pooling=False",
                ["Database:ApplyMigrationsOnStartup"] = "true"
            }));
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<TimeProvider>();
                services.AddSingleton<TimeProvider>(Clock);
                services.ConfigureAll<HttpClientFactoryOptions>(options => options.HttpMessageHandlerBuilderActions.Add(handlerBuilder =>
                    handlerBuilder.AdditionalHandlers.Add(new TokenCountingHandler(() => Interlocked.Increment(ref requests),
                        () => Interlocked.Exchange(ref stallPending, 0) == 1))));
            });
        }

        public override async ValueTask DisposeAsync()
        {
            await base.DisposeAsync();
            foreach (var suffix in new[] { "", "-wal", "-shm" }) File.Delete(databasePath + suffix);
        }
    }

    private sealed class TokenCountingHandler(Action increment, Func<bool> stall) : DelegatingHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri?.AbsolutePath == "/connect/token")
            {
                increment();
                if (stall()) await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            }
            return await base.SendAsync(request, cancellationToken);
        }
    }

    private sealed class MachineClock : TimeProvider
    {
        private TimeSpan offset;
        public override DateTimeOffset GetUtcNow() => DateTimeOffset.UtcNow + offset;
        public void Advance(TimeSpan duration) => offset += duration;
    }
}
