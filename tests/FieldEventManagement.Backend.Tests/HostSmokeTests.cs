using System.Net;
using System.Text.Json;
using FieldEventManagement.Backend.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace FieldEventManagement.Backend.Tests;

[Trait("TestType", "Component")]
public sealed class HostSmokeTests
{
    [Fact]
    public async Task ProblemDetailsPreserveW3cTraceCorrelation()
    {
        await using var factory = CreateFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        using var request = new HttpRequestMessage(HttpMethod.Get, "/missing-route");
        const string traceId = "0123456789abcdef0123456789abcdef";
        request.Headers.Add("traceparent", $"00-{traceId}-0123456789abcdef-01");
        using var response = await client.SendAsync(request, CancellationToken.None);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(CancellationToken.None));
        Assert.Equal(traceId, body.RootElement.GetProperty("correlationId").GetString());
    }
    [Fact]
    public async Task LivenessDoesNotDependOnSqlAvailability()
    {
        await using var factory = CreateFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        using var response = await client.GetAsync("/health/live", CancellationToken.None);
        response.EnsureSuccessStatusCode();
        Assert.Contains("FieldEventManagement.Backend", await response.Content.ReadAsStringAsync(CancellationToken.None));
    }

    [Fact]
    public async Task OpenApiIncludesCarterLivenessEndpoint()
    {
        await using var factory = CreateFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        var response = await client.GetStringAsync("/openapi/v1.json", CancellationToken.None);
        Assert.Contains("/health/live", response);
        var actual = System.Text.Json.Nodes.JsonNode.Parse(response)!;
        var exported = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "backend-openapi.json")))!;
        Assert.True(System.Text.Json.Nodes.JsonNode.DeepEquals(actual["paths"], exported["paths"]), "Exported OpenAPI paths differ from the running host.");
        Assert.True(System.Text.Json.Nodes.JsonNode.DeepEquals(actual["components"], exported["components"]), "Exported OpenAPI schemas differ from the running host.");
    }

    [Fact]
    public async Task WorkflowAndPushContractsHaveStableIdsAndTypedOperationsAndErrors()
    {
        await using var factory = CreateFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        using var document = JsonDocument.Parse(await client.GetStringAsync("/openapi/v1.json", CancellationToken.None));
        var paths = document.RootElement.GetProperty("paths");
        var identifiers = new HashSet<string>(StringComparer.Ordinal);
        string[] businessPrefixes = ["/api/v1/events", "/api/v1/push", "/api/v1/notifications", "/api/v1/available-events", "/api/v1/assignment-requests", "/api/v1/technicians"];
        foreach (var path in paths.EnumerateObject().Where(path => businessPrefixes.Any(prefix => path.Name.StartsWith(prefix, StringComparison.Ordinal))))
            foreach (var operation in path.Value.EnumerateObject().Where(operation => operation.Name is "get" or "post" or "delete"))
            {
                var identifier = operation.Value.GetProperty("operationId").GetString();
                Assert.False(string.IsNullOrWhiteSpace(identifier));
                Assert.True(identifiers.Add(identifier), "Operation IDs must be unique across the generated SDK.");
            }
        var schemas = document.RootElement.GetProperty("components").GetProperty("schemas");
        Assert.Equal("uuid", schemas.GetProperty("EventCommand").GetProperty("properties").GetProperty("operationId").GetProperty("format").GetString());
        Assert.Equal("boolean", schemas.GetProperty("InboxItem").GetProperty("properties").GetProperty("acknowledgementEligible").GetProperty("type").GetString());
        Assert.NotEmpty(schemas.GetProperty("EventCommandKind").GetProperty("enum").EnumerateArray());
        var commands = paths.GetProperty("/api/v1/events/{id}/commands").GetProperty("post");
        Assert.Equal("SubmitEventCommand", commands.GetProperty("operationId").GetString());
        Assert.True(commands.GetProperty("responses").GetProperty("409").GetProperty("content").TryGetProperty("application/problem+json", out _));
        var enrollment = paths.GetProperty("/api/v1/push/subscriptions").GetProperty("post");
        Assert.Equal("EnrollPushSubscription", enrollment.GetProperty("operationId").GetString());
        Assert.True(enrollment.GetProperty("responses").GetProperty("503").GetProperty("content").TryGetProperty("application/problem+json", out _));
    }

    private static WebApplicationFactory<Program> CreateFactory() => new TestBackendFactory();

    private sealed class TestBackendFactory : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.ConfigureTestServices(services =>
            {
                var initializer = services.Single(service => service.ServiceType == typeof(IHostedService)
                    && service.ImplementationType == typeof(BackendDatabaseInitializer));
                services.Remove(initializer);
                var outbox = services.Single(service => service.ServiceType == typeof(IHostedService)
                    && service.ImplementationType == typeof(FieldEventManagement.Backend.Features.Outbox.OutboxWorker));
                services.Remove(outbox);
                var push = services.Single(service => service.ServiceType == typeof(IHostedService)
                    && service.ImplementationType == typeof(FieldEventManagement.Backend.Features.Push.PushDeliveryWorker));
                services.Remove(push);
                var presence = services.Single(service => service.ServiceType == typeof(IHostedService)
                    && service.ImplementationType == typeof(FieldEventManagement.Backend.Features.Realtime.PresenceMonitor));
                services.Remove(presence);
            });
            builder.UseEnvironment("Development")
                .ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Backend:SqlConnectionString"] = "Server=localhost;Database=FieldEvents;Integrated Security=true;Encrypt=true;TrustServerCertificate=false",
                    ["Backend:AllowedOrigins:0"] = "https://localhost:4200"
                }));
        }
    }
}
