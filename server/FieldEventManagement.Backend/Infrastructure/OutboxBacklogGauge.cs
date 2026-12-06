using System.Diagnostics.Metrics;
using FieldEventManagement.Backend.Persistence;
using FieldEventManagement.Backend.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace FieldEventManagement.Backend.Infrastructure;

/// <summary>Publishes the unfinished outbox row count whenever the metrics reader collects.</summary>
public sealed class OutboxBacklogGauge : IDisposable
{
    private readonly object gate = new();
    private readonly IServiceScopeFactory scopes;
    private bool disposed;
    private readonly Meter meter = new(TelemetryRegistration.MeterName);

    public OutboxBacklogGauge(IServiceScopeFactory scopes)
    {
        this.scopes = scopes;
        Gauge = meter.CreateObservableGauge("outbox.backlog", Measure);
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
            var database = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var backlog = database.OutboxMessages.AsNoTracking()
                .LongCount(value => value.Stage != OutboxStage.Completed && value.Stage != OutboxStage.DeadLetter);
            return [new Measurement<long>(backlog)];
        }
        catch (Exception)
        {
            // Telemetry must never interrupt collection while the database is unavailable.
            return [];
        }
    }
}
