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
