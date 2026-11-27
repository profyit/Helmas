using FieldEventManagement.Agent.Configuration;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace FieldEventManagement.Agent.Health;

public sealed class DurableIngestionHealthCheck(IOptions<DeliveryOptions> options) : IHealthCheck
{
    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var settings = options.Value;
        return Task.FromResult(HealthCheckResult.Unhealthy("Durable ingestion is not initialized; backlog counts are unavailable.",
            data: new Dictionary<string, object>
            {
                ["initialized"] = false,
                ["maxOutstandingItems"] = settings.MaxOutstandingItems,
                ["maxOutstandingPayloadBytes"] = settings.MaxOutstandingPayloadBytes,
                ["maxStorageBytes"] = settings.MaxStorageBytes,
                ["minFreeDiskBytes"] = settings.MinFreeDiskBytes,
                ["maxBodyBytes"] = settings.MaxBodyBytes,
                ["deliveredPayloadRetention"] = settings.DeliveredPayloadRetention,
                ["cleanupInterval"] = settings.CleanupInterval
            }));
    }
}
