using System.Diagnostics.Metrics;
using FieldEventManagement.Agent.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FieldEventManagement.Agent.Infrastructure;

/// <summary>Publishes the unfinished queue row count whenever the metrics reader collects.</summary>
public sealed class QueueBacklogGauge(IServiceScopeFactory scopes)
{
    private readonly ObservableGauge<long> gauge = TelemetryRegistration.Meter.CreateObservableGauge(
        "queue.backlog", () => Measure(scopes));

    public ObservableGauge<long> Gauge => gauge;

    private static Measurement<long>[] Measure(IServiceScopeFactory scopes)
    {
        try
        {
            using var scope = scopes.CreateScope();
            var database = scope.ServiceProvider.GetRequiredService<AgentDbContext>();
            var backlog = database.QueuedEvents.AsNoTracking()
                .LongCount(value => value.Status == QueueStatus.Pending || value.Status == QueueStatus.Processing);
            return [new Measurement<long>(backlog)];
        }
        catch (Exception)
        {
            // Telemetry must never interrupt collection while the database is unavailable.
            return [];
        }
    }
}
