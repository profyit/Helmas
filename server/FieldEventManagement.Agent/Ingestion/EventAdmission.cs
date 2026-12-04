using System.Text;
using FieldEventManagement.Agent.Persistence;
using FieldEventManagement.Contracts;
using Microsoft.EntityFrameworkCore;

namespace FieldEventManagement.Agent.Ingestion;

public enum AdmissionDisposition { Accepted, Conflict, Unavailable }
public sealed record AdmissionResult(AdmissionDisposition Disposition, SourceReceipt? Receipt, string? Reason = null);

public sealed class EventAdmission(AgentDbContext database, QueueCapacity capacity, QueueWakeup wakeup, TimeProvider clock)
{
    /// <summary>Accepts a validated payload only after durable receipt/queue storage; identical retries reuse its receipt.</summary>
    public async Task<AdmissionResult> AdmitAsync(EventPayload payload, CancellationToken cancellationToken)
    {
        var json = CanonicalPayload.Serialize(payload);
        var hash = CanonicalPayload.Hash(json);
        // EF uses SQLite's non-deferred serializable transaction (BEGIN IMMEDIATE).
        // Lock before reading count/bytes; never upgrade a read transaction after checking capacity.
        await using var transaction = await database.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken);
        var receipt = await database.IngestionReceipts.AsNoTracking().SingleOrDefaultAsync(value =>
            value.SourceId == payload.SourceId && value.ExternalEventId == payload.ExternalEventId, cancellationToken);
        if (receipt is not null)
            return receipt.PayloadHash == hash
                ? new(AdmissionDisposition.Accepted, new(receipt.MessageId, receipt.AcceptedAtUtc))
                : new(AdmissionDisposition.Conflict, null);
        var bytes = Encoding.UTF8.GetByteCount(json);
        var measured = await capacity.MeasureAsync(bytes, cancellationToken);
        if (measured.RejectionReason is not null) return new(AdmissionDisposition.Unavailable, null, measured.RejectionReason);
        var now = clock.GetUtcNow();
        var id = Guid.CreateVersion7(now);
        database.IngestionReceipts.Add(new()
        {
            MessageId = id,
            SourceId = payload.SourceId,
            ExternalEventId = payload.ExternalEventId,
            PayloadHash = hash,
            AcceptedAtUtc = now
        });
        database.QueuedEvents.Add(new()
        {
            MessageId = id,
            SourceId = payload.SourceId,
            ExternalEventId = payload.ExternalEventId,
            PayloadJson = json,
            PayloadBytes = bytes,
            AcceptedAtUtc = now,
            NextAttemptAtUtc = now
        });
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        wakeup.Signal();
        return new(AdmissionDisposition.Accepted, new(id, now));
    }
}
