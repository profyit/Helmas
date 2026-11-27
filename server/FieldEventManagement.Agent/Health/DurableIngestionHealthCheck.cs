using FieldEventManagement.Agent.Configuration;
using FieldEventManagement.Agent.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace FieldEventManagement.Agent.Health;

public sealed class DurableIngestionHealthCheck(IOptions<DeliveryOptions> options, IServiceScopeFactory scopes) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var settings = options.Value;
        await using var scope = scopes.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<AgentDbContext>();
        if (!await database.Database.CanConnectAsync(cancellationToken)
            || (await database.Database.GetPendingMigrationsAsync(cancellationToken)).Any())
            return HealthCheckResult.Unhealthy("Durable queue schema unavailable.", data: new Dictionary<string, object>
            {
                ["initialized"] = false,
                ["storeInitialized"] = false
            });
        var outstanding = database.QueuedEvents.Where(item => item.Status != QueueStatus.Delivered);
        return HealthCheckResult.Unhealthy("Queue storage initialized; durable ingestion is pending Phase 3.",
            data: new Dictionary<string, object>
            {
                ["initialized"] = false,
                ["storeInitialized"] = true,
                ["outstandingItems"] = await outstanding.CountAsync(cancellationToken),
                ["outstandingPayloadBytes"] = await outstanding.SumAsync(item => item.PayloadBytes, cancellationToken),
                ["maxOutstandingItems"] = settings.MaxOutstandingItems,
                ["maxOutstandingPayloadBytes"] = settings.MaxOutstandingPayloadBytes,
                ["maxStorageBytes"] = settings.MaxStorageBytes,
                ["minFreeDiskBytes"] = settings.MinFreeDiskBytes,
                ["maxBodyBytes"] = settings.MaxBodyBytes,
                ["deliveredPayloadRetention"] = settings.DeliveredPayloadRetention,
                ["cleanupInterval"] = settings.CleanupInterval
            });
    }
}
