using System.Data;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using FieldEventManagement.Agent.Configuration;
using FieldEventManagement.Agent.Delivery;
using FieldEventManagement.Agent.Ingestion;
using FieldEventManagement.Agent.Operations;
using FieldEventManagement.Agent.Persistence;
using FieldEventManagement.Contracts;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace FieldEventManagement.Agent.Tests;

[Trait("TestType", "Integration")]
public sealed class AgentSqlServerTests : IAsyncLifetime
{
    private readonly string databaseName = $"FieldEventsAgentTest_{Guid.NewGuid():N}";
    private readonly QueueClock clock = new();
    private readonly DeliveryOptions options = new()
    {
        MaxOutstandingItems = 2,
        MaxOutstandingPayloadBytes = 65536,
        MaxStorageBytes = long.MaxValue,
        LeaseDuration = TimeSpan.FromSeconds(30),
        MaxAttempts = 3,
        DeliveredPayloadRetention = TimeSpan.FromHours(1)
    };
    private string masterConnection = "";
    private string connectionString = "";
    private bool created;
    private ServiceProvider services = null!;

    public async Task InitializeAsync()
    {
        var configured = Environment.GetEnvironmentVariable("Backend__SqlConnectionString")
            ?? throw new InvalidOperationException("Set Backend__SqlConnectionString to the trusted SQL test instance; only uniquely named fixture databases are created/removed.");
        var builder = new SqlConnectionStringBuilder(configured) { InitialCatalog = "master" };
        masterConnection = builder.ConnectionString;
        // Production startup must create the missing catalog, not just migrate existing tables.
        created = true;
        builder.InitialCatalog = databaseName;
        connectionString = builder.ConnectionString;
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:AgentDatabase"] = builder.ConnectionString,
            ["Database:ApplyMigrationsOnStartup"] = "true"
        }).Build();
        var collection = new ServiceCollection().AddLogging();
        collection.AddSingleton<IConfiguration>(configuration);
        collection.AddAgentStorage();
        collection.AddSingleton<TimeProvider>(clock);
        collection.AddSingleton<IOptions<DeliveryOptions>>(Options.Create(options));
        collection.AddSingleton<QueueWakeup>();
        collection.AddSingleton<DeliveryRetry>();
        collection.AddScoped<IQueueStorageProbe, QueueStorageProbe>();
        collection.AddScoped<QueueCapacity>();
        collection.AddScoped<EventAdmission>();
        collection.AddScoped<QueueDeliveryStore>();
        collection.AddScoped<QueueMaintenance>();
        services = collection.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        var initializer = new AgentDatabaseInitializer(services.GetRequiredService<IServiceScopeFactory>(), configuration);
        await initializer.StartAsync(CancellationToken.None);
        await initializer.StartAsync(CancellationToken.None);
    }

    [Fact]
    public async Task HttpHostUsesSqlAndReturnsDurableDuplicateReceipt()
    {
        await using var application = new AgentTestApplication { SqlConnectionString = connectionString };
        using var client = application.CreateSourceClient();
        var payload = CanonicalPayloadTests.Valid();
        using var first = await client.PostAsJsonAsync("/api/v1/source/events", payload, CancellationToken.None);
        Assert.Equal(HttpStatusCode.Accepted, first.StatusCode);
        var receipt = await first.Content.ReadFromJsonAsync<SourceReceipt>(CancellationToken.None);
        using var duplicate = await client.PostAsJsonAsync("/api/v1/source/events", payload, CancellationToken.None);
        Assert.Equal(HttpStatusCode.Accepted, duplicate.StatusCode);
        Assert.Equal(receipt, await duplicate.Content.ReadFromJsonAsync<SourceReceipt>(CancellationToken.None));
        await using var scope = services.CreateAsyncScope();
        Assert.True(await scope.ServiceProvider.GetRequiredService<AgentDbContext>().IngestionReceipts.AnyAsync(
            value => value.MessageId == receipt!.MessageId && value.SourceId == "fixture-source", CancellationToken.None));
    }

    [Fact]
    public async Task DefaultProviderCreatesMissingDatabaseMigratesAndMeasuresActualSqlStorage()
    {
        await using var scope = services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<AgentDbContext>();
        Assert.IsType<SqlServerAgentDbContext>(database);
        Assert.True(database.Database.IsSqlServer());
        Assert.False(database.Database.HasPendingModelChanges());
        Assert.Empty(await database.Database.GetPendingMigrationsAsync(CancellationToken.None));
        var storage = await scope.ServiceProvider.GetRequiredService<IQueueStorageProbe>().MeasureAsync(CancellationToken.None);
        Assert.True(storage.StorageBytes > 0);
        Assert.True(storage.FreeDiskBytes > 0);
        var readiness = await scope.ServiceProvider.GetRequiredService<QueueCapacity>().MeasureAsync(1, CancellationToken.None);
        Assert.Null(readiness.RejectionReason);
    }

    [Fact]
    public async Task ConcurrentRetriesAndDistinctIdsRespectAtomicCapacity()
    {
        var payload = CanonicalPayloadTests.Valid();
        var retries = await Task.WhenAll(Enumerable.Range(0, 12).Select(_ => AdmitAsync(payload)));
        Assert.All(retries, result => Assert.Equal(AdmissionDisposition.Accepted, result.Disposition));
        Assert.Single(retries.Select(value => value.Receipt!.MessageId).Distinct());
        Assert.Equal(AdmissionDisposition.Conflict, (await AdmitAsync(payload with { Title = "changed" })).Disposition);
        var distinct = await Task.WhenAll(Enumerable.Range(0, 8).Select(index => AdmitAsync(payload with { ExternalEventId = $"distinct-{index}" })));
        Assert.Single(distinct, result => result.Disposition == AdmissionDisposition.Accepted);
        Assert.Equal(7, distinct.Count(value => value.Disposition == AdmissionDisposition.Unavailable));
        await using var scope = services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<AgentDbContext>();
        Assert.Equal(2, await database.QueuedEvents.CountAsync(CancellationToken.None));
        Assert.Equal(2, await database.IngestionReceipts.CountAsync(CancellationToken.None));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExhaustedConnectionPoolRemainsClassifiedAsUnavailable(bool asynchronous)
    {
        var limited = new SqlConnectionStringBuilder(connectionString)
        {
            MaxPoolSize = 1,
            ConnectTimeout = 1,
            ApplicationName = databaseName
        };
        await using var occupied = new SqlConnection(limited.ConnectionString);
        await occupied.OpenAsync(CancellationToken.None);
        var builder = new DbContextOptionsBuilder<SqlServerAgentDbContext>();
        AgentStorage.ConfigureSqlServer(builder, limited.ConnectionString);
        await using var database = new SqlServerAgentDbContext(builder.Options);
        IOException failure;
        if (asynchronous)
            failure = await Assert.ThrowsAsync<IOException>(() => database.Database.OpenConnectionAsync(CancellationToken.None));
        else
            failure = Assert.Throws<IOException>(() => database.Database.OpenConnection());
        Assert.IsType<InvalidOperationException>(failure.InnerException);
        Assert.True(AgentStorage.IsUnavailable(failure));
    }

    [Fact]
    public async Task ConcurrentLeasesFenceOldCompletionAndCleanupKeepsReceipt()
    {
        var payload = CanonicalPayloadTests.Valid();
        var accepted = await AdmitAsync(payload);
        var claims = await Task.WhenAll(Enumerable.Range(0, 6).Select(index => ClaimAsync($"owner-{index}")));
        var claimed = Assert.Single(claims.SelectMany(value => value));
        clock.Advance(options.LeaseDuration + TimeSpan.FromSeconds(1));
        var replacement = Assert.Single(await ClaimAsync("replacement"));
        Assert.Equal(claimed.MessageId, replacement.MessageId);
        Assert.NotEqual(claimed.Version, replacement.Version);
        await using (var scope = services.CreateAsyncScope())
        {
            var store = scope.ServiceProvider.GetRequiredService<QueueDeliveryStore>();
            Assert.False(await store.CompleteAsync(claimed.MessageId, claimed.LeaseOwner!, new(DeliveryDisposition.Delivered), CancellationToken.None));
            Assert.True(await store.CompleteAsync(claimed.MessageId, "replacement", new(DeliveryDisposition.Delivered), CancellationToken.None));
        }
        clock.Advance(options.DeliveredPayloadRetention + TimeSpan.FromSeconds(1));
        await using (var scope = services.CreateAsyncScope())
        {
            Assert.Equal(1, await scope.ServiceProvider.GetRequiredService<QueueMaintenance>().CleanupAsync(CancellationToken.None));
            Assert.Empty(await scope.ServiceProvider.GetRequiredService<AgentDbContext>().QueuedEvents.ToListAsync(CancellationToken.None));
        }
        Assert.Equal(accepted.Receipt, (await AdmitAsync(payload)).Receipt);
        Assert.Empty(await ClaimAsync("after-cleanup"));
    }

    [Fact]
    public async Task SqlConstraintsRetainCaseSensitiveIdentityAndUtf8ByteAccounting()
    {
        var payload = CanonicalPayloadTests.Valid();
        await AdmitAsync(payload);
        Assert.Equal(AdmissionDisposition.Accepted, (await AdmitAsync(payload with { ExternalEventId = payload.ExternalEventId.ToUpperInvariant() })).Disposition);
        await using var scope = services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<AgentDbContext>();
        var row = await database.QueuedEvents.FirstAsync(CancellationToken.None);
        row.PayloadJson = "{\"text\":\"שלום 😀\"}";
        row.PayloadBytes = Encoding.UTF8.GetByteCount(row.PayloadJson);
        await database.SaveChangesAsync(CancellationToken.None);
        row.PayloadBytes++;
        await Assert.ThrowsAsync<DbUpdateException>(() => database.SaveChangesAsync(CancellationToken.None));
    }

    private async Task<AdmissionResult> AdmitAsync(EventPayload payload)
    {
        await using var scope = services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<EventAdmission>().AdmitAsync(payload, CancellationToken.None);
    }

    private async Task<List<QueuedEvent>> ClaimAsync(string owner)
    {
        await using var scope = services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<QueueDeliveryStore>().ClaimAsync(owner, 1, CancellationToken.None);
    }

    public async Task DisposeAsync()
    {
        if (services is not null) await services.DisposeAsync();
        if (created)
            await ExecuteMasterAsync("IF DB_ID(@name) IS NOT NULL BEGIN DECLARE @sql nvarchar(max)=N'ALTER DATABASE '+QUOTENAME(@name)+N' SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE '+QUOTENAME(@name); EXEC sys.sp_executesql @sql; END");
    }

    private async Task ExecuteMasterAsync(string text)
    {
        await using var connection = new SqlConnection(masterConnection);
        await connection.OpenAsync(CancellationToken.None);
        await using var command = new SqlCommand(text, connection);
        command.Parameters.Add("@name", SqlDbType.NVarChar, 128).Value = databaseName;
        await command.ExecuteNonQueryAsync(CancellationToken.None);
    }
}
