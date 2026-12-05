using FieldEventManagement.Agent.Configuration;
using FieldEventManagement.Agent.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace FieldEventManagement.Agent.Ingestion;

public sealed record QueueMeasurement(long OutstandingItems, long OutstandingPayloadBytes,
    long StorageBytes, long FreeDiskBytes, string? RejectionReason);

public sealed class QueueCapacity(AgentDbContext database, IQueueStorageProbe storage, IOptions<DeliveryOptions> options)
{
    public async Task<QueueMeasurement> MeasureAsync(long additionalBytes, CancellationToken cancellationToken)
    {
        var outstanding = database.QueuedEvents.Where(value => value.Status != QueueStatus.Delivered);
        var count = await outstanding.LongCountAsync(cancellationToken);
        var bytes = await outstanding.SumAsync(value => value.PayloadBytes, cancellationToken);
        var disk = await storage.MeasureAsync(cancellationToken);
        var limits = options.Value;
        var reason = OutstandingRejection(count, bytes, additionalBytes, limits)
            ?? (disk.StorageBytes >= limits.MaxStorageBytes ? "storage-watermark"
                : disk.FreeDiskBytes < limits.MinFreeDiskBytes ? "free-space-watermark" : null);
        return new(count, bytes, disk.StorageBytes, disk.FreeDiskBytes, reason);
    }

    private static string? OutstandingRejection(long count, long bytes, long additionalBytes, DeliveryOptions limits) =>
        count >= limits.MaxOutstandingItems ? "outstanding-count"
            : bytes >= limits.MaxOutstandingPayloadBytes || additionalBytes > limits.MaxOutstandingPayloadBytes - bytes ? "outstanding-bytes" : null;
}
