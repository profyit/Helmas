using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using FieldEventManagement.Backend.Domain.Events;
using FieldEventManagement.Backend.Features.Outbox;
using FieldEventManagement.Backend.Features.Push;
using FieldEventManagement.Backend.Features.Realtime;
using FieldEventManagement.Backend.Features.Workflow;
using FieldEventManagement.Backend.Infrastructure;
using FieldEventManagement.Backend.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FieldEventManagement.Backend.Tests.Integration;

/// <summary>
/// Gate B/C evidence: worker spans and domain meters are observable through the framework
/// ActivityListener/MeterListener — no collector or new test package required.
/// </summary>
[Trait("Category", "Integration")]
[Trait("TestType", "Integration")]
public sealed class TelemetryEmissionTests : IAsyncLifetime, IDisposable
{
    private readonly NotificationFixture fixture = new();
    private readonly ConcurrentBag<Activity> activities = [];
    private readonly ConcurrentBag<(string Name, double Value, KeyValuePair<string, object?>[] Tags)> measurements = [];
    private ActivityListener? activityListener;
    private MeterListener? meterListener;

    public Task InitializeAsync() => fixture.InitializeAsync();

    public void Dispose()
    {
        activityListener?.Dispose();
        meterListener?.Dispose();
    }

    public Task DisposeAsync()
    {
        Dispose();
        return fixture.DisposeAsync();
    }

    private void AttachListeners()
    {
        activityListener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == "FieldEventManagement.Backend",
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activity => activities.Add(activity)
        };
        ActivitySource.AddActivityListener(activityListener);
        meterListener = new MeterListener();
        meterListener.InstrumentPublished = (instrument, listener) =>
        {
            if (instrument.Meter.Name == "FieldEventManagement.Backend") listener.EnableMeasurementEvents(instrument);
        };
        meterListener.SetMeasurementEventCallback<long>((instrument, value, tags, _) =>
            measurements.Add((instrument.Name, value, tags.ToArray())));
        meterListener.SetMeasurementEventCallback<double>((instrument, value, tags, _) =>
            measurements.Add((instrument.Name, value, tags.ToArray())));
        meterListener.Start();
    }

    [Fact]
    public async Task OutboxDispatchEmitsSpanAndBacklogGaugeReportsUnfinishedWork()
    {
        AttachListeners();
        var row = new OutboxMessage
        {
            WorkKind = OutboxWorkKind.LiveInvalidation,
            OperationId = Guid.NewGuid(),
            Audience = "dispatchers",
            NextAttemptAtUtc = fixture.Clock.GetUtcNow()
        };
        row.PayloadJson = System.Text.Json.JsonSerializer.Serialize(new EventInvalidation(row.OperationId, null, InvalidationKind.EventChanged));
        await using (var setup = fixture.Database.CreateContext())
        {
            setup.OutboxMessages.Add(row);
            await setup.SaveChangesAsync(CancellationToken.None);
        }
        using var gauge = new OutboxBacklogGauge(fixture.Services.GetRequiredService<IServiceScopeFactory>());
        meterListener!.RecordObservableInstruments();
        Assert.Contains(measurements, measurement => measurement.Name == "outbox.backlog" && measurement.Value >= 1);

        fixture.Outbox.ScanInterval = TimeSpan.FromMilliseconds(10);
        using var worker = ActivatorUtilities.CreateInstance<OutboxWorker>(fixture.Services);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await worker.StartAsync(deadline.Token);
        try
        {
            while (true)
            {
                await using var database = fixture.Database.CreateContext();
                var current = await database.OutboxMessages.AsNoTracking().SingleAsync(value => value.Id == row.Id, deadline.Token);
                if (current.Stage == OutboxStage.Completed) break;
                await Task.Delay(10, deadline.Token);
            }
        }
        finally { await worker.StopAsync(CancellationToken.None); }

        Assert.Contains(activities, activity => activity.OperationName == "outbox.dispatch"
            && Equals(activity.GetTagItem("outbox.work_kind"), OutboxWorkKind.LiveInvalidation.ToString())
            && Equals(activity.GetTagItem("outbox.outcome"), "success"));
    }

    [Fact]
    public async Task PushDeliveryEmitsSpanCounterAndDurationHistogram()
    {
        AttachListeners();
        var seed = await fixture.SeedAsync(fixture.TechnicianId);
        var principal = await fixture.SessionAsync(fixture.TechnicianId, "Technician");
        var subscription = await fixture.SubscriptionAsync(principal, Guid.NewGuid().ToString("N"));
        await using (var database = fixture.Database.CreateContext())
        {
            database.NotificationDeliveries.Add(new NotificationDelivery
            {
                NotificationId = seed.Notification,
                SubscriptionId = subscription.Id,
                UserId = fixture.TechnicianId,
                NextAttemptAtUtc = fixture.Clock.GetUtcNow()
            });
            await database.SaveChangesAsync(CancellationToken.None);
        }

        fixture.Outbox.ScanInterval = TimeSpan.FromMilliseconds(10);
        using var worker = ActivatorUtilities.CreateInstance<PushDeliveryWorker>(fixture.Services);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await worker.StartAsync(deadline.Token);
        try
        {
            while (true)
            {
                await using var database = fixture.Database.CreateContext();
                var delivery = await database.NotificationDeliveries.AsNoTracking().SingleAsync(deadline.Token);
                if (delivery.Stage == NotificationDeliveryStage.Sent) break;
                await Task.Delay(10, deadline.Token);
            }
        }
        finally { await worker.StopAsync(CancellationToken.None); }

        Assert.Contains(activities, activity => activity.OperationName == "push.delivery"
            && Equals(activity.GetTagItem("push.outcome"), PushOutcome.Accepted.ToString()));
        Assert.Contains(measurements, measurement => measurement.Name == "push.deliveries" && measurement.Value >= 1
            && measurement.Tags.Any(tag => tag.Key == "outcome" && Equals(tag.Value, PushOutcome.Accepted.ToString())));
        Assert.Contains(measurements, measurement => measurement.Name == "push.delivery.duration" && measurement.Value > 0
            && measurement.Tags.Any(tag => tag.Key == "outcome" && Equals(tag.Value, PushOutcome.Accepted.ToString())));
        Assert.Single(fixture.Sender.Calls);
    }

    [Fact]
    public async Task WorkflowCommandEmitsSpanAndOutcomeCounter()
    {
        AttachListeners();
        var workflow = new WorkflowFixture();
        await workflow.InitializeAsync();
        try
        {
            var id = await workflow.CreateEventAsync();
            var command = await workflow.CommandAsync(id, new(EventCommandKind.AddComment, Text: "Telemetry check"));
            var result = await workflow.ExecuteAsync(new(id, workflow.Dispatcher, command));
            Assert.Equal(CommandDisposition.Completed, result.Disposition);
        }
        finally { await workflow.DisposeAsync(); }

        Assert.Contains(activities, activity => activity.OperationName == "workflow.command"
            && Equals(activity.GetTagItem("workflow.command_kind"), EventCommandKind.AddComment.ToString())
            && Equals(activity.GetTagItem("workflow.disposition"), CommandDisposition.Completed.ToString()));
        Assert.Contains(measurements, measurement => measurement.Name == "workflow.commands" && measurement.Value >= 1
            && measurement.Tags.Any(tag => tag.Key == "command_kind" && Equals(tag.Value, EventCommandKind.AddComment.ToString()))
            && measurement.Tags.Any(tag => tag.Key == "disposition" && Equals(tag.Value, CommandDisposition.Completed.ToString())));
    }
}
