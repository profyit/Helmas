using System.Diagnostics.Metrics;
using FieldEventManagement.Backend.Persistence;
using FieldEventManagement.Backend.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace FieldEventManagement.Backend.Infrastructure;

/// <summary>Publishes the unfinished outbox row count whenever the metrics reader collects.</summary>
public sealed class OutboxBacklogGauge(IServiceScopeFactory scopes)
{
    private readonly ObservableGauge<long> gauge = TelemetryRegistration.Meter.CreateObservableGauge(
        "outbox.backlog", () => Measure(scopes));

    public ObservableGauge<long> Gauge => gauge;

    private static Measurement<long>[] Measure(IServiceScopeFactory scopes)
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
