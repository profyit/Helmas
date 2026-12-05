using FieldEventManagement.Agent.Configuration;
using FieldEventManagement.Agent.Delivery;
using FieldEventManagement.Agent.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace FieldEventManagement.Agent.Persistence;

public sealed class QueueDeliveryStore(AgentDbContext database, IOptions<DeliveryOptions> options, TimeProvider clock, DeliveryRetry retry)
{
    /// <summary>Leases due or abandoned work atomically; each claim consumes an attempt before network delivery.</summary>
    public async Task<List<QueuedEvent>> ClaimAsync(string owner, int count, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        await using var transaction = await AgentStorage.BeginWriteAsync(database, cancellationToken);
        var rows = await database.QueuedEvents.Where(value =>
            value.Status == QueueStatus.Pending && value.NextAttemptAtUtc <= now
            || value.Status == QueueStatus.Processing && value.LeaseExpiresAtUtc <= now)
            .OrderBy(value => value.NextAttemptAtUtc).ThenBy(value => value.MessageId).Take(count).ToListAsync(cancellationToken);
        var claimed = new List<QueuedEvent>();
        foreach (var row in rows)
        {
            if (row.Attempts >= options.Value.MaxAttempts)
            {
                row.Status = QueueStatus.DeadLetter;
                row.LeaseOwner = null;
                row.LeaseExpiresAtUtc = null;
                row.LastErrorCode = "attempts-exhausted";
                Audit(row, QueueAuditAction.DeadLettered, owner, now);
                TelemetryRegistration.QueueDeadLetters.Add(1);
                continue;
            }
            row.Status = QueueStatus.Processing;
            row.LeaseOwner = owner;
            row.LeaseExpiresAtUtc = now + options.Value.LeaseDuration;
            row.Attempts++;
            Audit(row, QueueAuditAction.Claimed, owner, now);
            claimed.Add(row);
        }
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return claimed;
    }

    /// <summary>Records an outcome only for the current unexpired lease; false means the worker no longer owns it.</summary>
    public async Task<bool> CompleteAsync(Guid id, string owner, DeliveryResult result, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        await using var transaction = await AgentStorage.BeginWriteAsync(database, cancellationToken);
        var row = await database.QueuedEvents.SingleOrDefaultAsync(value => value.MessageId == id
            && value.Status == QueueStatus.Processing && value.LeaseOwner == owner && value.LeaseExpiresAtUtc > now, cancellationToken);
        if (row is null) return false;
        ApplyResult(row, result, now);
        Audit(row, row.Status switch
        {
            QueueStatus.Delivered => QueueAuditAction.Delivered,
            QueueStatus.DeadLetter => QueueAuditAction.DeadLettered,
            _ => QueueAuditAction.RetryScheduled
        }, owner, now);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    private void ApplyResult(QueuedEvent row, DeliveryResult result, DateTimeOffset now)
    {
        row.Status = CompletionStatus(result.Disposition, row.Attempts);
        if (row.Status == QueueStatus.DeadLetter) TelemetryRegistration.QueueDeadLetters.Add(1);
        row.LastErrorCode = result.ErrorCode;
        row.LeaseOwner = null;
        row.LeaseExpiresAtUtc = null;
        if (row.Status == QueueStatus.Delivered) row.DeliveredAtUtc = now;
        if (row.Status == QueueStatus.Pending) row.NextAttemptAtUtc = now + retry.Delay(row.Attempts, result.RetryAfter);
    }

    private QueueStatus CompletionStatus(DeliveryDisposition disposition, int attempts) => disposition switch
    {
        DeliveryDisposition.Delivered => QueueStatus.Delivered,
        DeliveryDisposition.DeadLetter => QueueStatus.DeadLetter,
        _ => attempts >= options.Value.MaxAttempts ? QueueStatus.DeadLetter : QueueStatus.Pending
    };

    private void Audit(QueuedEvent row, QueueAuditAction action, string actor, DateTimeOffset now) => database.QueueAudits.Add(new()
    { MessageId = row.MessageId, Action = action, Actor = actor, AtUtc = now, ErrorCode = row.LastErrorCode, Attempt = row.Attempts });
}
