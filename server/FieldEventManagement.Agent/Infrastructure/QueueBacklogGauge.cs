using System.Diagnostics.Metrics;
using FieldEventManagement.Agent.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FieldEventManagement.Agent.Infrastructure;

/// <summary>Publishes the unfinished queue row count whenever the metrics reader collects.</summary>
public sealed class QueueBacklogGauge : IDisposable
{
    private readonly object gate = new();
    private readonly IServiceScopeFactory scopes;
    private bool disposed;
    private readonly Meter meter = new(TelemetryRegistration.MeterName);

    public QueueBacklogGauge(IServiceScopeFactory scopes)
    {
        this.scopes = scopes;
        Gauge = meter.CreateObservableGauge("queue.backlog", Measure);
    }

    public ObservableGauge<long> Gauge { get; }

    public void Dispose()
    {
        // Wait for any active database read before the host disposes its services.
        lock (gate) disposed = true;
        meter.Dispose();
    }

    private Measurement<long>[] Measure()
    {
        lock (gate)
        {
            if (disposed) return [];
            return ReadBacklog();
        }
    }

    private Measurement<long>[] ReadBacklog()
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
