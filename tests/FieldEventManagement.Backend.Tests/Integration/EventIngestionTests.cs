using FieldEventManagement.Backend.Features.Ingestion;
using FieldEventManagement.Backend.Persistence;
using FieldEventManagement.Backend.Persistence.Entities;
using FieldEventManagement.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace FieldEventManagement.Backend.Tests.Integration;

[Trait("Category", "Integration")]
[Trait("TestType", "Integration")]
public sealed class EventIngestionTests(SqlDatabaseFixture fixture) : IClassFixture<SqlDatabaseFixture>
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task WinnerCommittedAfterDuplicateReadIsResolvedFromACleanContext(bool conflicting)
    {
        var envelope = Envelope();
        IngestionResult? winner = null;
        var barrier = new BeforeIngestionSave(async (_, token) =>
        {
            var payload = conflicting ? envelope.Payload with { Title = "Winner content differs" } : envelope.Payload;
            var input = envelope with { Payload = payload, PayloadHash = CanonicalPayload.Hash(CanonicalPayload.Serialize(payload)) };
            winner = await Service().HandleAsync(input, fixture.Demo.AgentClientId, token);
        });
        var services = new ServiceCollection().AddDbContext<AppDbContext>(options => options
            .UseSqlServer(fixture.ConnectionString).UseOpenIddict().AddInterceptors(barrier));
        await using var provider = services.BuildServiceProvider();
        var result = await new EventIngestionService(provider.GetRequiredService<IServiceScopeFactory>(), TimeProvider.System)
            .HandleAsync(envelope, fixture.Demo.AgentClientId, CancellationToken.None);
        Assert.Equal(1, barrier.Calls);
        Assert.NotNull(winner);
        Assert.Equal(IngestionOutcome.Created, winner.Outcome);
        Assert.Equal(conflicting ? IngestionOutcome.Conflict : IngestionOutcome.AlreadyAccepted, result.Outcome);
        if (!conflicting) Assert.Equal(winner.Receipt!.EventId, result.Receipt!.EventId);
        else Assert.Null(result.Receipt);
        await using var database = fixture.CreateContext();
        var persisted = Assert.Single(await database.Events.Where(value => value.MessageId == envelope.MessageId).ToArrayAsync(CancellationToken.None));
        Assert.Equal(conflicting ? "Winner content differs" : envelope.Payload.Title, persisted.Title);
        Assert.Single(await database.EventHistory.Where(value => value.EventId == persisted.Id).ToArrayAsync(CancellationToken.None));
        Assert.Equal(3, await database.OutboxMessages.CountAsync(value => value.OperationId == envelope.MessageId, CancellationToken.None));
    }

    [Fact]
    public async Task UnrelatedUniqueFailureCannotBeMistakenForAnAcceptedEnvelope()
    {
        var seed = Envelope();
        Assert.Equal(IngestionOutcome.Created, (await Service().HandleAsync(seed, fixture.Demo.AgentClientId, CancellationToken.None)).Outcome);
        await using var database = fixture.CreateContext();
        var collision = await database.OutboxMessages.Where(value => value.OperationId == seed.MessageId).Select(value => value.Id).FirstAsync(CancellationToken.None);
        var envelope = Envelope();
        var barrier = new BeforeIngestionSave((context, _) =>
        {
            var work = context.ChangeTracker.Entries<OutboxMessage>().First(value => value.State == EntityState.Added);
            work.Property(value => value.Id).CurrentValue = collision;
            return Task.CompletedTask;
        });
        var services = new ServiceCollection().AddDbContext<AppDbContext>(options => options
            .UseSqlServer(fixture.ConnectionString).UseOpenIddict().AddInterceptors(barrier));
        await using var provider = services.BuildServiceProvider();
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => new EventIngestionService(provider.GetRequiredService<IServiceScopeFactory>(), TimeProvider.System)
            .HandleAsync(envelope, fixture.Demo.AgentClientId, CancellationToken.None));
        Assert.True(Assert.IsType<Microsoft.Data.SqlClient.SqlException>(error.InnerException).Number is 2601 or 2627);
        Assert.Equal(1, barrier.Calls);
        Assert.False(await database.Events.AnyAsync(value => value.MessageId == envelope.MessageId, CancellationToken.None));
        Assert.False(await database.UserNotifications.AnyAsync(value => value.OperationId == envelope.MessageId, CancellationToken.None));
        Assert.False(await database.OutboxMessages.AnyAsync(value => value.OperationId == envelope.MessageId, CancellationToken.None));
        Assert.Equal(3, await database.OutboxMessages.CountAsync(value => value.OperationId == seed.MessageId, CancellationToken.None));
    }

    [Theory]
    [InlineData("null-payload")]
    [InlineData("empty-message")]
    [InlineData("version-four-message")]
    public async Task InvalidEnvelopeIdentityCannotWriteAnEvent(string fault)
    {
        var envelope = Envelope();
        var invalid = fault switch
        {
            "null-payload" => envelope with { Payload = null! },
            "empty-message" => envelope with { MessageId = Guid.Empty },
            _ => envelope with { MessageId = Guid.NewGuid() }
        };
        var result = await Service().HandleAsync(invalid, fixture.Demo.AgentClientId, CancellationToken.None);
        Assert.Equal(IngestionOutcome.Invalid, result.Outcome);
        Assert.Null(result.Receipt);
        await using var database = fixture.CreateContext();
        Assert.False(await database.Events.AnyAsync(value => value.ExternalEventId == envelope.Payload.ExternalEventId, CancellationToken.None));
    }

    private sealed class BeforeIngestionSave(Func<AppDbContext, CancellationToken, Task> action) : SaveChangesInterceptor
    {
        public int Calls;
        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (eventData.Context is AppDbContext context && context.ChangeTracker.Entries<Domain.Events.FieldEvent>().Any(value => value.State == EntityState.Added)
                && Interlocked.CompareExchange(ref Calls, 1, 0) == 0) await action(context, cancellationToken);
            return result;
        }
    }

    [Fact]
    public async Task ConcurrentDuplicatesCommitOneEventHistoryInboxAndBothOutboxKinds()
    {
        var envelope = Envelope();
        var service = Service();
        var results = await Task.WhenAll(Enumerable.Range(0, 12).Select(_ =>
            service.HandleAsync(envelope, fixture.Demo.AgentClientId, CancellationToken.None)));
        Assert.Single(results, value => value.Outcome == IngestionOutcome.Created);
        Assert.Single(results.Select(value => value.Receipt!.EventId).Distinct());
        await using var database = fixture.CreateContext();
        var id = results[0].Receipt!.EventId;
        Assert.Single(await database.Events.Where(value => value.MessageId == envelope.MessageId).ToListAsync(CancellationToken.None));
        var history = Assert.Single(await database.EventHistory.Where(value => value.EventId == id).ToListAsync(CancellationToken.None));
        Assert.Equal(Domain.Events.AuditActorType.Machine, history.ActorType);
        Assert.Equal(fixture.Demo.AgentClientId, history.ActorId);
        var inbox = Assert.Single(await database.UserNotifications.Where(value => value.EventId == id).ToListAsync(CancellationToken.None));
        Assert.Equal(NotificationKind.EventCreated, inbox.Kind);
        var work = await database.OutboxMessages.Where(value => value.OperationId == envelope.MessageId).ToListAsync(CancellationToken.None);
        Assert.Equal(3, work.Count);
        Assert.Contains(work, value => value.Audience == "technicians-available" && value.WorkKind == OutboxWorkKind.LiveInvalidation);
        Assert.Contains(work, value => value.WorkKind == OutboxWorkKind.LiveInvalidation && value.NotificationId == null);
        Assert.Contains(work, value => value.WorkKind == OutboxWorkKind.NotificationDelivery && value.NotificationId == inbox.Id);
        var retry = await Service().HandleAsync(envelope, fixture.Demo.AgentClientId, CancellationToken.None);
        Assert.Equal(IngestionOutcome.AlreadyAccepted, retry.Outcome);
        Assert.Equal(id, retry.Receipt!.EventId);
        Assert.Equal(results[0].Receipt!.PersistedAtUtc, retry.Receipt.PersistedAtUtc);
    }

    [Fact]
    public async Task IdempotencyChecksMessageAndExternalIdentitiesAndRecalculatesFingerprints()
    {
        var envelope = Envelope();
        var created = await Service().HandleAsync(envelope, fixture.Demo.AgentClientId, CancellationToken.None);
        Assert.Equal(IngestionOutcome.Created, created.Outcome);
        var otherMessage = envelope with { MessageId = Guid.CreateVersion7() };
        var duplicate = await Service().HandleAsync(otherMessage, fixture.Demo.AgentClientId, CancellationToken.None);
        Assert.Equal(IngestionOutcome.AlreadyAccepted, duplicate.Outcome);
        Assert.Equal(created.Receipt!.EventId, duplicate.Receipt!.EventId);
        Assert.Equal(otherMessage.MessageId, duplicate.Receipt.AcceptedMessageId);
        var changedPayload = envelope.Payload with { Title = "Conflicting title" };
        var changed = envelope with { Payload = changedPayload, PayloadHash = CanonicalPayload.Hash(CanonicalPayload.Serialize(changedPayload)) };
        Assert.Equal(IngestionOutcome.Conflict, (await Service().HandleAsync(changed, fixture.Demo.AgentClientId, CancellationToken.None)).Outcome);
        var otherExternal = envelope.Payload with { ExternalEventId = Guid.NewGuid().ToString() };
        var reusedMessage = envelope with { Payload = otherExternal, PayloadHash = CanonicalPayload.Hash(CanonicalPayload.Serialize(otherExternal)) };
        Assert.Equal(IngestionOutcome.Conflict, (await Service().HandleAsync(reusedMessage, fixture.Demo.AgentClientId, CancellationToken.None)).Outcome);
        Assert.Equal(IngestionOutcome.Invalid, (await Service().HandleAsync(envelope with { PayloadHash = new string('0', IngestionLimits.Hash) }, fixture.Demo.AgentClientId, CancellationToken.None)).Outcome);
    }

    [Fact]
    public async Task GrantAndPayloadValidationPrecedeAnyPersistence()
    {
        var envelope = Envelope();
        Assert.Equal(IngestionOutcome.Forbidden, (await Service().HandleAsync(envelope, "ungranted-agent", CancellationToken.None)).Outcome);
        var invalid = envelope with { Payload = envelope.Payload with { Priority = 0 } };
        Assert.Equal(IngestionOutcome.Invalid, (await Service().HandleAsync(invalid, fixture.Demo.AgentClientId, CancellationToken.None)).Outcome);
        await using var database = fixture.CreateContext();
        Assert.False(await database.Events.AnyAsync(value => value.MessageId == envelope.MessageId, CancellationToken.None));
    }

    [Fact]
    public async Task LostSuccessfulResponseIsResolvedFromTheCommittedIdentityWithoutDuplicatingSideEffects()
    {
        var failure = new LostResponseInterceptor();
        var services = new ServiceCollection().AddDbContext<AppDbContext>(options => options
            .UseSqlServer(fixture.ConnectionString).UseOpenIddict().AddInterceptors(failure));
        await using var provider = services.BuildServiceProvider();
        var service = new EventIngestionService(provider.GetRequiredService<IServiceScopeFactory>(), TimeProvider.System);
        var envelope = Envelope();
        await Assert.ThrowsAsync<IOException>(() => service.HandleAsync(envelope, fixture.Demo.AgentClientId, CancellationToken.None));
        var retry = await service.HandleAsync(envelope, fixture.Demo.AgentClientId, CancellationToken.None);
        Assert.Equal(IngestionOutcome.AlreadyAccepted, retry.Outcome);
        await using var database = fixture.CreateContext();
        Assert.Single(await database.Events.Where(value => value.MessageId == envelope.MessageId).ToListAsync(CancellationToken.None));
        Assert.Single(await database.EventHistory.Where(value => value.EventId == retry.Receipt!.EventId).ToListAsync(CancellationToken.None));
        Assert.Equal(3, await database.OutboxMessages.CountAsync(value => value.OperationId == envelope.MessageId, CancellationToken.None));
    }

    [Fact]
    public async Task FailureDuringOutboxInsertRollsBackEventHistoryAndInboxTogether()
    {
        var services = new ServiceCollection().AddDbContext<AppDbContext>(options => options
            .UseSqlServer(fixture.ConnectionString, sql => sql.MaxBatchSize(1)).UseOpenIddict().AddInterceptors(new RejectOutboxCommand()));
        await using var provider = services.BuildServiceProvider();
        var service = new EventIngestionService(provider.GetRequiredService<IServiceScopeFactory>(), TimeProvider.System);
        var envelope = Envelope();
        await using var database = fixture.CreateContext();
        var before = await database.EventHistory.LongCountAsync(CancellationToken.None);
        await Assert.ThrowsAsync<DbUpdateException>(() => service.HandleAsync(envelope, fixture.Demo.AgentClientId, CancellationToken.None));
        Assert.False(await database.Events.AnyAsync(value => value.MessageId == envelope.MessageId, CancellationToken.None));
        Assert.False(await database.UserNotifications.AnyAsync(value => value.OperationId == envelope.MessageId, CancellationToken.None));
        Assert.False(await database.OutboxMessages.AnyAsync(value => value.OperationId == envelope.MessageId, CancellationToken.None));
        Assert.Equal(before, await database.EventHistory.LongCountAsync(CancellationToken.None));
    }
    private sealed class RejectOutboxCommand : DbCommandInterceptor
    {
        public override ValueTask<InterceptionResult<System.Data.Common.DbDataReader>> ReaderExecutingAsync(
            System.Data.Common.DbCommand command, CommandEventData eventData,
            InterceptionResult<System.Data.Common.DbDataReader> result, CancellationToken cancellationToken = default)
        {
            if (command.CommandText.Contains("INSERT INTO [OutboxMessages]", StringComparison.Ordinal))
                throw new InvalidOperationException("Injected outbox insert failure");
            return ValueTask.FromResult(result);
        }
    }

    private EventIngestionService Service() => new(fixture.Services.GetRequiredService<IServiceScopeFactory>(), TimeProvider.System);
    private DeliveryEnvelope Envelope()
    {
        var payload = new EventPayload
        {
            SchemaVersion = 1,
            SourceId = fixture.Demo.SourceId,
            ExternalEventId = Guid.NewGuid().ToString(),
            Type = "test-alarm",
            Title = "Verified field event",
            Priority = EventPriority.Normal,
            OccurredAtUtc = DateTimeOffset.UtcNow.ToString(CanonicalPayload.TimestampFormat, System.Globalization.CultureInfo.InvariantCulture)
        };
        return new(Guid.CreateVersion7(), payload, CanonicalPayload.Hash(CanonicalPayload.Serialize(payload)));
    }
    private sealed class LostResponseInterceptor : SaveChangesInterceptor
    {
        private bool lost;
        public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
        {
            if (!lost) { lost = true; throw new IOException("Injected response loss after successful commit"); }
            return ValueTask.FromResult(result);
        }
    }
}
