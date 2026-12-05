using FieldEventManagement.Agent.Configuration;
using FieldEventManagement.Agent.Ingestion;
using FieldEventManagement.Agent.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace FieldEventManagement.Agent.Operations;

public sealed class QueueMaintenance(AgentDbContext database, QueueWakeup wakeup, TimeProvider clock, IOptions<DeliveryOptions> options)
{
    private const int CleanupBatchSize = 1000;

    public async Task<bool> ReplayAsync(Guid id, string actor, CancellationToken cancellationToken)
    {
        await using var transaction = await AgentStorage.BeginWriteAsync(database, cancellationToken);
        var row = await database.QueuedEvents.SingleOrDefaultAsync(value => value.MessageId == id && value.Status == QueueStatus.DeadLetter, cancellationToken);
        if (row is null) return false;
        database.QueueAudits.Add(new()
        {
            MessageId = id,
            Action = QueueAuditAction.OperatorReplayed,
            Actor = actor,
            AtUtc = clock.GetUtcNow(),
            ErrorCode = row.LastErrorCode,
            Attempt = row.Attempts
        });
        row.Status = QueueStatus.Pending;
        row.Attempts = 0;
        row.NextAttemptAtUtc = clock.GetUtcNow();
        row.LastErrorCode = null;
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        wakeup.Signal();
        return true;
    }

    public async Task<int> CleanupAsync(CancellationToken cancellationToken)
    {
        var threshold = clock.GetUtcNow() - options.Value.DeliveredPayloadRetention;
        // Receipts and audit history are independent of payload rows and survive cleanup.
        await using var transaction = await AgentStorage.BeginWriteAsync(database, cancellationToken);
        var deleted = await database.QueuedEvents.Where(value => value.Status == QueueStatus.Delivered && value.DeliveredAtUtc < threshold)
            .OrderBy(value => value.DeliveredAtUtc).ThenBy(value => value.MessageId).Take(CleanupBatchSize)
            .ExecuteDeleteAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return deleted;
    }
}
