using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using FieldEventManagement.Agent.Configuration;
using FieldEventManagement.Agent.Delivery;
using FieldEventManagement.Agent.Ingestion;
using FieldEventManagement.Agent.Persistence;
using FieldEventManagement.Contracts;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Http;

namespace FieldEventManagement.Agent.Tests;

public sealed class AgentTestApplication : WebApplicationFactory<Program>
{
    public string DatabasePath { get; } = Path.Combine(Path.GetTempPath(), $"field-events-api-{Guid.NewGuid():N}.db");
    public string SourceKey { get; } = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    public string OperatorKey { get; } = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    public TestQueueStorage Storage { get; } = new();
    public Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>>? BackendResponse { get; set; }
    public Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>>? TokenResponse { get; set; }
    public Func<DeliveryEnvelope, DeliveryResult> QueueResponse { get; set; } = _ => new(DeliveryDisposition.Retry, "fixture-unavailable");
    private int tokenRequests;
    public int TokenRequests => Volatile.Read(ref tokenRequests);
    public long Capacity { get; set; } = 100;
    public bool FailDatabaseWrites { get; set; }
    public Exception? DatabaseWriteException { get; set; }
    public bool FailCommit { get; set; }
    public bool UseRegisteredQueueTransport { get; set; }
    public DeliveryTransport Transport { get; set; } = DeliveryTransport.Rest;
    public string? SqlConnectionString { get; set; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development").ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Delivery:BackendUrl"] = "https://backend.tests.localhost",
            ["Delivery:Transport"] = ((int)Transport).ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["Delivery:MaxOutstandingItems"] = Capacity.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["MachineAuthentication:Issuer"] = "https://backend.tests.localhost/",
            ["MachineAuthentication:ClientId"] = "fixture-agent",
            ["MachineAuthentication:ClientSecret"] = "test-only-secret",
            ["AgentDatabase:Provider"] = SqlConnectionString is null ? "2" : "1",
            ["ConnectionStrings:AgentDatabase"] = SqlConnectionString ?? $"Data Source={DatabasePath};Pooling=False;Default Timeout=2",
            ["Database:ApplyMigrationsOnStartup"] = "true",
            ["SourceAuthentication:Sources:0:SourceId"] = "fixture-source",
            ["SourceAuthentication:Sources:0:ApiKeySha256"] = Digest(SourceKey),
            ["SourceAuthentication:PermitLimit"] = "1000",
            ["OperatorAuthentication:Id"] = "fixture-operator",
            ["OperatorAuthentication:ApiKeySha256"] = Digest(OperatorKey)
        }));
        builder.ConfigureTestServices(services =>
        {
            services.AddDbContext<AgentDbContext>(options => options.AddInterceptors(new WriteFailureInterceptor(this), new CommitFailureInterceptor(this)));
            services.RemoveAll<IQueueStorageProbe>();
            services.AddSingleton<IQueueStorageProbe>(Storage);
            if (!UseRegisteredQueueTransport)
            {
                services.RemoveAll<IEventTransport>();
                services.AddSingleton<IEventTransport>(new FixtureQueueTransport(this));
            }
            services.ConfigureAll<HttpClientFactoryOptions>(options => options.HttpMessageHandlerBuilderActions.Add(handlerBuilder =>
                handlerBuilder.AdditionalHandlers.Add(new FixtureBackendHandler(this))));
            services.AddGrpcClient<Grpc.Health.V1.Health.HealthClient>()
                .ConfigurePrimaryHttpMessageHandler(() => new ControlledGrpcTransport());
            services.AddGrpcClient<FieldEventManagement.Contracts.Grpc.Ingestion.IngestionClient>()
                .ConfigurePrimaryHttpMessageHandler(() => new ControlledGrpcTransport());
        });
    }

    public HttpClient CreateSourceClient()
    {
        var client = CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        client.DefaultRequestHeaders.Add("X-Api-Key", SourceKey);
        return client;
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        foreach (var suffix in new[] { "", "-wal", "-shm" }) File.Delete(DatabasePath + suffix);
    }
    private static string Digest(string key) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)));

    private sealed class WriteFailureInterceptor(AgentTestApplication owner) : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (owner.DatabaseWriteException is { } exception) throw exception;
            if (owner.FailDatabaseWrites) throw new DbUpdateException("Injected write failure");
            return ValueTask.FromResult(result);
        }
    }
    private sealed class CommitFailureInterceptor(AgentTestApplication owner) : DbTransactionInterceptor
    {
        public override ValueTask<InterceptionResult> TransactionCommittingAsync(System.Data.Common.DbTransaction transaction,
            TransactionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
        {
            if (owner.FailCommit) throw new IOException("Injected commit failure");
            return ValueTask.FromResult(result);
        }
    }
    private sealed class FixtureQueueTransport(AgentTestApplication owner) : IEventTransport
    {
        public Task<DeliveryResult> DeliverAsync(DeliveryEnvelope envelope, CancellationToken cancellationToken) => Task.FromResult(owner.QueueResponse(envelope));
    }
    private sealed class ControlledGrpcTransport : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("The fixture's controlled response handler must complete gRPC requests before network transport.");
    }

    private sealed class FixtureBackendHandler(AgentTestApplication owner) : DelegatingHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri?.AbsolutePath == "/connect/token")
            {
                var number = Interlocked.Increment(ref owner.tokenRequests);
                if (owner.TokenResponse is { } tokenResponse) return tokenResponse(request, cancellationToken);
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                { Content = JsonContent.Create(new { access_token = "fixture-token-" + number, token_type = "Bearer", expires_in = 600 }) });
            }
            if (owner.BackendResponse is { } respond) return respond(request, cancellationToken);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        }
    }
}
