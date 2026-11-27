using FieldEventManagement.Agent.Configuration;
using FieldEventManagement.Agent.Ingestion;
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
        var measurement = await scope.ServiceProvider.GetRequiredService<QueueCapacity>().MeasureAsync(1, cancellationToken);
        return new HealthCheckResult(measurement.RejectionReason is null ? HealthStatus.Healthy : HealthStatus.Unhealthy,
            "Durable queue admission readiness.",
            data: new Dictionary<string, object>
            {
                ["initialized"] = true,
                ["storeInitialized"] = true,
                ["storageBytes"] = measurement.StorageBytes,
                ["freeDiskBytes"] = measurement.FreeDiskBytes,
                ["rejectionReason"] = measurement.RejectionReason ?? "none",
                ["outstandingItems"] = measurement.OutstandingItems,
                ["outstandingPayloadBytes"] = measurement.OutstandingPayloadBytes,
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
