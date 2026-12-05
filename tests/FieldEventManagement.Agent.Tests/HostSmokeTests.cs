using System.Net;
using System.Text.Json;
using FieldEventManagement.Agent.Health;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FieldEventManagement.Agent.Tests;

[Trait("TestType", "Component")]
public sealed class HostSmokeTests
{
    [Theory]
    [InlineData(HttpStatusCode.OK, "Healthy")]
    [InlineData(HttpStatusCode.ServiceUnavailable, "Unhealthy")]
    public async Task BacklogAndDependencyHealthRemainSeparate(HttpStatusCode backendStatus, string expected)
    {
        await using var factory = new AgentFactory(backendStatus);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        using var live = await client.GetAsync("/health/live", CancellationToken.None);
        Assert.Equal(HttpStatusCode.OK, live.StatusCode);
        using var ready = await client.GetAsync("/health/ready", CancellationToken.None);
        Assert.Equal(HttpStatusCode.OK, ready.StatusCode);
        Assert.Equal(0, factory.BackendProbeCount);
        using var diagnostic = await client.GetAsync("/health/diagnostics", CancellationToken.None);
        using var body = JsonDocument.Parse(await diagnostic.Content.ReadAsStringAsync(CancellationToken.None));
        var checks = body.RootElement.GetProperty("checks");
        Assert.Equal(expected, checks.GetProperty("backend").GetProperty("status").GetString());
        var queue = checks.GetProperty("durable-ingestion");
        Assert.Equal("Healthy", queue.GetProperty("status").GetString());
        Assert.True(queue.GetProperty("data").GetProperty("initialized").GetBoolean());
        Assert.True(queue.GetProperty("data").GetProperty("storeInitialized").GetBoolean());
        Assert.Equal(0, queue.GetProperty("data").GetProperty("outstandingItems").GetInt32());
        Assert.Equal(32768, queue.GetProperty("data").GetProperty("maxBodyBytes").GetInt32());
        Assert.Equal(1, factory.BackendProbeCount);
    }

    [Fact]
    public async Task ProductionDoesNotExposeDetailedDiagnostics()
    {
        await using var factory = new AgentFactory(HttpStatusCode.OK, "Production");
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        using var response = await client.GetAsync("/health/diagnostics", CancellationToken.None);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(0, factory.BackendProbeCount);
    }

    [Fact]
    public async Task ProblemDetailsPreserveW3cTraceCorrelation()
    {
        await using var factory = new AgentFactory(HttpStatusCode.OK);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        using var request = new HttpRequestMessage(HttpMethod.Get, "/missing-route");
        const string traceId = "0123456789abcdef0123456789abcdef";
        request.Headers.Add("traceparent", $"00-{traceId}-0123456789abcdef-01");
        using var response = await client.SendAsync(request, CancellationToken.None);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(CancellationToken.None));
        Assert.Equal(traceId, body.RootElement.GetProperty("correlationId").GetString());
    }

    private sealed class AgentFactory(HttpStatusCode backendStatus, string environment = "Development") : WebApplicationFactory<Program>
    {
        private readonly string databasePath = Path.Combine(Path.GetTempPath(), $"field-events-host-{Guid.NewGuid():N}.db");
        private int probeCount;
        public int BackendProbeCount => Volatile.Read(ref probeCount);

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment(environment).ConfigureAppConfiguration((_, configuration) => configuration
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Delivery:BackendUrl"] = "https://backend.invalid",
                    ["MachineAuthentication:Issuer"] = "https://identity.tests.localhost/",
                    ["MachineAuthentication:ClientId"] = "test-agent",
                    ["MachineAuthentication:ClientSecret"] = "test-only-client-secret",
                    ["AgentDatabase:Provider"] = "2",
                    ["ConnectionStrings:AgentDatabase"] = $"Data Source={databasePath};Pooling=False",
                    ["Database:ApplyMigrationsOnStartup"] = "true"
                }));
            builder.ConfigureServices(services => services.AddHttpClient<BackendConnectivityHealthCheck>()
                .ConfigurePrimaryHttpMessageHandler(() => new ProbeHandler(backendStatus, () => Interlocked.Increment(ref probeCount))));
        }

        public override async ValueTask DisposeAsync()
        {
            await base.DisposeAsync();
            foreach (var suffix in new[] { "", "-wal", "-shm" }) File.Delete(databasePath + suffix);
        }
    }

    private sealed class ProbeHandler(HttpStatusCode status, Action recordRequest) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            recordRequest();
            return Task.FromResult(new HttpResponseMessage(status));
        }
    }
}
