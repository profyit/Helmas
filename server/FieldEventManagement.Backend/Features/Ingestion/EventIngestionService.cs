using FieldEventManagement.Backend.Domain.Events;
using FieldEventManagement.Backend.Persistence;
using FieldEventManagement.Backend.Persistence.Entities;
using FieldEventManagement.Contracts;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using DomainPriority = FieldEventManagement.Backend.Domain.Events.EventPriority;

namespace FieldEventManagement.Backend.Features.Ingestion;

public enum IngestionOutcome { Created, AlreadyAccepted, Invalid, Forbidden, Conflict }
public sealed record IngestionResult(IngestionOutcome Outcome, BackendReceipt? Receipt = null,
    Dictionary<string, string[]>? Errors = null);

public sealed class EventIngestionService(IServiceScopeFactory scopes, TimeProvider clock)
{
    /// <summary>Validates source authority and content, then persists the event and outbox together or replays its receipt.</summary>
    public async Task<IngestionResult> HandleAsync(DeliveryEnvelope envelope, string agentId, CancellationToken cancellationToken)
    {
        if (envelope.Payload is null) return new(IngestionOutcome.Invalid);
        var validation = await new EventPayloadValidator().ValidateAsync(envelope.Payload, cancellationToken);
        if (!validation.IsValid) return new(IngestionOutcome.Invalid, Errors: new(validation.ToDictionary()));
        if (!ValidMessageId(envelope.MessageId)) return new(IngestionOutcome.Invalid);
        var payload = envelope.Payload;
        var hash = CanonicalPayload.Hash(CanonicalPayload.Serialize(payload));
        if (envelope.PayloadHash != hash) return new(IngestionOutcome.Invalid);
        await using var scope = scopes.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var strategy = database.Database.CreateExecutionStrategy();
        // The envelope identity survives an uncertain commit. Every retry opens a clean
        // context and checks durable uniqueness before attempting another transaction.
        return await strategy.ExecuteAsync(async () =>
        {
            await using var attempt = scopes.CreateAsyncScope();
            var context = attempt.ServiceProvider.GetRequiredService<AppDbContext>();
            if (!await GrantedAsync(context, agentId, payload.SourceId, cancellationToken)) return new(IngestionOutcome.Forbidden);
            var duplicate = await FindExistingAsync(context, envelope, hash, cancellationToken);
            if (duplicate is not null) return duplicate;
            EventPayloadValidator.TryTimestamp(payload.OccurredAtUtc, out var occurred);
            var value = FieldEvent.Create(new(envelope.MessageId, payload.SourceId, payload.ExternalEventId, hash, agentId),
                new(payload.Type, payload.Title, payload.Description, payload.LocationLabel, payload.Latitude, payload.Longitude,
                    (DomainPriority)(int)payload.Priority, occurred), clock);
            context.Events.Add(value);
            await AddNotificationsAsync(context, value, cancellationToken);
            try { await context.SaveChangesAsync(cancellationToken); }
            catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: 2601 or 2627 })
            {
                await using var resolution = scopes.CreateAsyncScope();
                var clean = resolution.ServiceProvider.GetRequiredService<AppDbContext>();
                var resolved = await FindExistingAsync(clean, envelope, hash, cancellationToken);
                if (resolved is not null) return resolved;
                throw;
            }
            return new(IngestionOutcome.Created, BackendReceipt.Create(value.Id, envelope.MessageId, value.ReceivedAtUtc, IngestionReceiptDisposition.Created));
        });
    }

    private static bool ValidMessageId(Guid id) => id != Guid.Empty && id.Version == 7;

    private static Task<bool> GrantedAsync(AppDbContext database, string agent, string source, CancellationToken cancellationToken) =>
        (from grant in database.AgentSourceGrants
         join origin in database.EventSources on grant.SourceId equals origin.Id
         where grant.AgentClientId == agent && grant.SourceId == source && grant.IsEnabled && origin.IsEnabled
         select grant).AnyAsync(cancellationToken);

    /// <summary>Accepts duplicate identities only when source identity and content match the original committed event.</summary>
    private static async Task<IngestionResult?> FindExistingAsync(AppDbContext database, DeliveryEnvelope envelope,
        string hash, CancellationToken cancellationToken)
    {
        var matches = await database.Events.AsNoTracking().Where(value => value.MessageId == envelope.MessageId
            || value.SourceId == envelope.Payload.SourceId && value.ExternalEventId == envelope.Payload.ExternalEventId)
            .Take(2).ToListAsync(cancellationToken);
        if (matches.Count == 0) return null;
        var existing = matches[0];
        if (matches.Count != 1 || !MatchesPayload(existing, envelope, hash))
            return new(IngestionOutcome.Conflict);
        // Acknowledge this validated envelope; the EventId/received time always identify
        // the original commit, even if a producer retried through a fresh Agent store.
        return new(IngestionOutcome.AlreadyAccepted, BackendReceipt.Create(existing.Id, envelope.MessageId, existing.ReceivedAtUtc, IngestionReceiptDisposition.AlreadyAccepted));
    }

    private static bool MatchesPayload(FieldEvent existing, DeliveryEnvelope envelope, string hash) =>
        existing.SourceId == envelope.Payload.SourceId && existing.ExternalEventId == envelope.Payload.ExternalEventId && existing.PayloadHash == hash;

    private async Task AddNotificationsAsync(AppDbContext database, FieldEvent value, CancellationToken cancellationToken)
    {
        var dispatchers = await (from user in database.Users
                                 join membership in database.UserRoles on user.Id equals membership.UserId
                                 join role in database.Roles on membership.RoleId equals role.Id
                                 where user.IsEnabled && role.NormalizedName == IdentityRoles.Normalized.Dispatcher
                                 select user.Id).Distinct().ToListAsync(cancellationToken);
        var now = clock.GetUtcNow();
        foreach (var userId in dispatchers)
        {
            var notification = new UserNotification
            {
                UserId = userId,
                EventId = value.Id,
                Kind = NotificationKind.EventCreated,
                OperationId = value.MessageId,
                Title = "New event",
                Message = "A new field event is available.",
                CreatedAtUtc = now
            };
            database.UserNotifications.Add(notification);
            database.OutboxMessages.Add(new()
            {
                WorkKind = OutboxWorkKind.NotificationDelivery,
                NotificationId = notification.Id,
                OperationId = value.MessageId,
                NextAttemptAtUtc = now
            });
        }
        database.OutboxMessages.Add(new()
        {
            WorkKind = OutboxWorkKind.LiveInvalidation,
            OperationId = value.MessageId,
            Audience = "technicians-available",
            PayloadJson = System.Text.Json.JsonSerializer.Serialize(new Realtime.EventInvalidation(value.MessageId, null, Realtime.InvalidationKind.AvailableEventsChanged)),
            NextAttemptAtUtc = now
        });
        database.OutboxMessages.Add(new()
        {
            WorkKind = OutboxWorkKind.LiveInvalidation,
            OperationId = value.MessageId,
            Audience = "dispatchers",
            PayloadJson = System.Text.Json.JsonSerializer.Serialize(new Realtime.EventInvalidation(value.MessageId, value.Id, Realtime.InvalidationKind.EventCreated)),
            NextAttemptAtUtc = now
        });
    }
}
