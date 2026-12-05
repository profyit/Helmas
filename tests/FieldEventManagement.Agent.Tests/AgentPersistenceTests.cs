using System.Text;
using FieldEventManagement.Agent.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FieldEventManagement.Agent.Tests;

[Trait("TestType", "Persistence")]
public sealed class AgentPersistenceTests : IAsyncLifetime
{
    private readonly string databasePath = Path.Combine(Path.GetTempPath(), $"field-events-queue-{Guid.NewGuid():N}.db");
    private AgentDbContext CreateContext() => new(new DbContextOptionsBuilder<AgentDbContext>()
        .UseSqlite($"Data Source={databasePath};Pooling=False;Default Timeout=5").Options);

    public async Task InitializeAsync()
    {
        await using var context = CreateContext();
        await context.Database.MigrateAsync(CancellationToken.None);
    }



    public Task DisposeAsync()
    {
        foreach (var suffix in new[] { "", "-wal", "-shm" }) File.Delete(databasePath + suffix);
        return Task.CompletedTask;
    }

    [Fact]
    public async Task InitializerIsRepeatableAndMigrationOptOutFailsOnMissingSchema()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Database:ApplyMigrationsOnStartup"] = "true"
        }).Build();
        var services = new ServiceCollection().AddDbContext<AgentDbContext>(options => options.UseSqlite($"Data Source={databasePath};Pooling=False"));
        await using var provider = services.BuildServiceProvider();
        var initializer = new AgentDatabaseInitializer(provider.GetRequiredService<IServiceScopeFactory>(), config);
        await initializer.StartAsync(CancellationToken.None);
        await using (var context = CreateContext()) { Add(context, "source", "id"); await context.SaveChangesAsync(CancellationToken.None); }
        await initializer.StartAsync(CancellationToken.None);
        await using (var context = CreateContext())
        {
            Assert.Single(await context.QueuedEvents.ToListAsync(CancellationToken.None));
            Assert.Empty(await context.Database.GetPendingMigrationsAsync(CancellationToken.None));
        }
        var missingPath = databasePath + ".missing";
        try
        {
            await using var missing = new ServiceCollection().AddDbContext<AgentDbContext>(options => options.UseSqlite($"Data Source={missingPath};Pooling=False")).BuildServiceProvider();
            var disabled = new AgentDatabaseInitializer(missing.GetRequiredService<IServiceScopeFactory>(), new ConfigurationBuilder().Build());
            await Assert.ThrowsAsync<InvalidOperationException>(() => disabled.StartAsync(CancellationToken.None));
        }
        finally { File.Delete(missingPath); }
    }

    [Theory]
    [InlineData("Data Source=:memory:")]
    [InlineData("Data Source=volatile;Mode=Memory")]
    public async Task InitializerRejectsVolatileStorageBeforeCreatingASchema(string connectionString)
    {
        await using var services = new ServiceCollection().AddDbContext<AgentDbContext>(options => options.UseSqlite(connectionString)).BuildServiceProvider();
        var initializer = new AgentDatabaseInitializer(services.GetRequiredService<IServiceScopeFactory>(), new ConfigurationBuilder().Build());
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => initializer.StartAsync(CancellationToken.None));
        Assert.Contains("durable SQLite file", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ReadinessRejectsAConnectableStoreWithoutMigrations()
    {
        var path = databasePath + ".unmigrated";
        try
        {
            await using var services = new ServiceCollection()
                .AddSingleton(Microsoft.Extensions.Options.Options.Create(new FieldEventManagement.Agent.Configuration.DeliveryOptions()))
                .AddDbContext<AgentDbContext>(options => options.UseSqlite($"Data Source={path};Pooling=False"))
                .BuildServiceProvider();
            var check = new FieldEventManagement.Agent.Health.DurableIngestionHealthCheck(
                services.GetRequiredService<Microsoft.Extensions.Options.IOptions<FieldEventManagement.Agent.Configuration.DeliveryOptions>>(),
                services.GetRequiredService<IServiceScopeFactory>());
            var result = await check.CheckHealthAsync(new Microsoft.Extensions.Diagnostics.HealthChecks.HealthCheckContext(), CancellationToken.None);
            Assert.Equal(Microsoft.Extensions.Diagnostics.HealthChecks.HealthStatus.Unhealthy, result.Status);
            Assert.Equal(false, result.Data["initialized"]);
            Assert.Equal(false, result.Data["storeInitialized"]);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public async Task RetainedReceiptsEnforceCaseSensitiveIdentityAfterPayloadCleanup()
    {
        await using (var context = CreateContext())
        {
            Add(context, "source", "id"); Add(context, "Source", "id"); Add(context, "source", "Id");
            await context.SaveChangesAsync(CancellationToken.None);
            Assert.Equal(3, await context.QueuedEvents.CountAsync(CancellationToken.None));
            var delivered = await context.QueuedEvents.ToListAsync(CancellationToken.None);
            foreach (var item in delivered)
            {
                item.Status = QueueStatus.Delivered;
                item.DeliveredAtUtc = DateTimeOffset.UtcNow;
            }
            await context.SaveChangesAsync(CancellationToken.None);
            context.QueuedEvents.RemoveRange(delivered);
            await context.SaveChangesAsync(CancellationToken.None);
            Assert.Equal(3, await context.IngestionReceipts.CountAsync(CancellationToken.None));
        }
        await using var duplicate = CreateContext();
        Add(duplicate, "source", "id");
        await Assert.ThrowsAsync<DbUpdateException>(() => duplicate.SaveChangesAsync(CancellationToken.None));
    }

    [Fact]
    public async Task ConcurrentClaimsDetectStaleVersion()
    {
        await using (var setup = CreateContext()) { Add(setup, "source", "id"); await setup.SaveChangesAsync(CancellationToken.None); }
        await using var first = CreateContext();
        await using var second = CreateContext();
        var a = await first.QueuedEvents.SingleAsync(CancellationToken.None);
        var b = await second.QueuedEvents.SingleAsync(CancellationToken.None);
        a.Attempts++;
        b.Attempts++;
        a.Status = b.Status = QueueStatus.Processing;
        a.LeaseOwner = "worker-one";
        b.LeaseOwner = "worker-two";
        a.LeaseExpiresAtUtc = b.LeaseExpiresAtUtc = DateTimeOffset.UtcNow.AddMinutes(1);
        await first.SaveChangesAsync(CancellationToken.None);
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync(CancellationToken.None));
    }

    [Fact]
    public async Task ReceiptAndPayloadRollbackTogetherAndUtcDatesSortOnServer()
    {
        await using (var context = CreateContext())
        {
            await using var transaction = await context.Database.BeginTransactionAsync(CancellationToken.None);
            Add(context, "source", "rolled-back");
            await context.SaveChangesAsync(CancellationToken.None);
            await transaction.RollbackAsync(CancellationToken.None);
        }
        await using var verification = CreateContext();
        Assert.Empty(await verification.IngestionReceipts.ToListAsync(CancellationToken.None));
        Assert.Empty(await verification.QueuedEvents.ToListAsync(CancellationToken.None));
        var first = Add(verification, "source", "first");
        first.NextAttemptAtUtc = new DateTimeOffset(2026, 11, 27, 14, 0, 0, TimeSpan.FromHours(2));
        var second = Add(verification, "source", "second");
        second.NextAttemptAtUtc = first.NextAttemptAtUtc.AddMinutes(1);
        await verification.SaveChangesAsync(CancellationToken.None);
        verification.ChangeTracker.Clear();
        var rows = await verification.QueuedEvents.OrderBy(row => row.NextAttemptAtUtc).ToListAsync(CancellationToken.None);
        Assert.Equal("first", rows[0].ExternalEventId);
        Assert.All(rows, row => Assert.Equal(TimeSpan.Zero, row.NextAttemptAtUtc.Offset));
    }

    [Fact]
    public async Task DatabaseRejectsWrongByteCountsAndIdentityMismatch()
    {
        await using var context = CreateContext();
        var item = Add(context, "source", "id");
        item.PayloadBytes--;
        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync(CancellationToken.None));
        context.ChangeTracker.Clear();
        item = Add(context, "source", "different");
        item.ExternalEventId = "mismatched";
        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync(CancellationToken.None));
    }

    [Fact]
    public async Task LookupTablesJoinForDisplayAndRejectUndefinedStatusValues()
    {
        await using var context = CreateContext();
        Add(context, "source", "id");
        await context.SaveChangesAsync(CancellationToken.None);
        // A stored numeric status resolves to its display row by join.
        var display = await context.Database.SqlQueryRaw<string>(
            "SELECT [l].[DisplayName] FROM [QueuedEvents] [q] JOIN [QueueStatuses] [l] ON [l].[Id] = [q].[Status] WHERE [q].[SourceId] = 'source'")
            .ToListAsync(CancellationToken.None);
        Assert.Equal("Pending", Assert.Single(display));
        // Values outside the seeded vocabulary are rejected by the foreign key, not stored.
        await Assert.ThrowsAsync<SqliteException>(() =>
            context.Database.ExecuteSqlRawAsync("UPDATE [QueuedEvents] SET [Status] = 99 WHERE [SourceId] = 'source'", CancellationToken.None));
    }

    [Fact]
    public async Task RetainedReceiptsAreImmutable()
    {
        await using var context = CreateContext();
        Add(context, "source", "id"); await context.SaveChangesAsync(CancellationToken.None);
        var receipt = await context.IngestionReceipts.SingleAsync(CancellationToken.None);
        receipt.PayloadHash = new string('b', 64);
        await Assert.ThrowsAsync<InvalidOperationException>(() => context.SaveChangesAsync(CancellationToken.None));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SynchronousSaveAdvancesVersionsAndPreservesAppendOnlyRecords(bool mutateAudit)
    {
        await using var context = CreateContext();
        var row = Add(context, "source", Guid.NewGuid().ToString());
        context.SaveChanges();
        var originalVersion = row.Version;
        row.LastErrorCode = "verified-update";
        var audit = new QueueAudit { MessageId = row.MessageId, Action = QueueAuditAction.Claimed, Actor = "original", AtUtc = DateTimeOffset.UtcNow, Attempt = 1 };
        context.QueueAudits.Add(audit);
        context.SaveChanges();
        Assert.NotEqual(originalVersion, row.Version);
        if (mutateAudit) audit.Actor = "tampered";
        else (await context.IngestionReceipts.SingleAsync(CancellationToken.None)).PayloadHash = new string('b', 64);
        Assert.Throws<InvalidOperationException>(() => context.SaveChanges());
        await using var verification = CreateContext();
        Assert.Equal("original", (await verification.QueueAudits.SingleAsync(CancellationToken.None)).Actor);
        Assert.Equal(new string('a', 64), (await verification.IngestionReceipts.SingleAsync(CancellationToken.None)).PayloadHash);
        Assert.Equal(row.Version, (await verification.QueuedEvents.SingleAsync(CancellationToken.None)).Version);
    }

    private static QueuedEvent Add(AgentDbContext context, string source, string external)
    {
        var id = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        context.IngestionReceipts.Add(new IngestionReceipt
        {
            MessageId = id,
            SourceId = source,
            ExternalEventId = external,
            PayloadHash = new string('a', 64),
            AcceptedAtUtc = now
        });
        const string payload = "{\"title\":\"אירוע\"}";
        var item = new QueuedEvent
        {
            MessageId = id,
            SourceId = source,
            ExternalEventId = external,
            PayloadJson = payload,
            PayloadBytes = Encoding.UTF8.GetByteCount(payload),
            AcceptedAtUtc = now,
            NextAttemptAtUtc = now
        };
        context.QueuedEvents.Add(item);
        return item;
    }
}
