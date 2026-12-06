using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using FieldEventManagement.Agent.Configuration;
using FieldEventManagement.Agent.Delivery;
using FieldEventManagement.Agent.Infrastructure;
using FieldEventManagement.Agent.Ingestion;
using FieldEventManagement.Agent.Persistence;
using FieldEventManagement.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FieldEventManagement.Agent.Tests;

/// <summary>
/// Gate C evidence for the Agent host: the queue forwarding span, forwarding/dead-letter
/// counters and the backlog gauge are observable through the framework listeners.
/// </summary>
[Trait("TestType", "Persistence")]
public sealed class QueueTelemetryTests : IClassFixture<DurableQueueFixture>, IDisposable
{
    private readonly DurableQueueFixture fixture;
    private readonly ConcurrentBag<Activity> activities = [];
    private readonly ConcurrentBag<(string Name, double Value, KeyValuePair<string, object?>[] Tags)> measurements = [];
    private ActivityListener? activityListener;
    private MeterListener? meterListener;

    public QueueTelemetryTests(DurableQueueFixture fixture) => this.fixture = fixture;

    public void Dispose()
    {
        activityListener?.Dispose();
        meterListener?.Dispose();
    }

    private void AttachListeners()
    {
        activityListener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == "FieldEventManagement.Agent",
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activity => activities.Add(activity)
        };
        ActivitySource.AddActivityListener(activityListener);
        meterListener = new MeterListener();
        meterListener.InstrumentPublished = (instrument, listener) =>
        {
            if (instrument.Meter.Name == "FieldEventManagement.Agent") listener.EnableMeasurementEvents(instrument);
        };
        meterListener.SetMeasurementEventCallback<long>((instrument, value, tags, _) =>
            measurements.Add((instrument.Name, value, tags.ToArray())));
        meterListener.Start();
    }

    [Fact]
    public void DisposedBacklogGaugeStopsCollecting()
    {
        using var gauge = new QueueBacklogGauge(fixture.Services.GetRequiredService<IServiceScopeFactory>());
        var reads = 0;
        meterListener = new MeterListener
        {
            InstrumentPublished = (instrument, listener) =>
            {
                if (ReferenceEquals(instrument, gauge.Gauge)) listener.EnableMeasurementEvents(instrument);
            }
        };
        meterListener.SetMeasurementEventCallback<long>((_, _, _, _) => Interlocked.Increment(ref reads));
        meterListener.Start();
        meterListener.RecordObservableInstruments();
        Assert.Equal(1, reads);

        gauge.Dispose();
        meterListener.RecordObservableInstruments();
        Assert.Equal(1, reads);
    }

    [Fact]
    public async Task ForwardingEmitsSpanCountersAndBacklogGauge()
    {
        AttachListeners();
        await SeedAsync();
        using var gauge = new QueueBacklogGauge(fixture.Services.GetRequiredService<IServiceScopeFactory>());
        meterListener!.RecordObservableInstruments();
        Assert.Contains(measurements, measurement => measurement.Name == "queue.backlog" && measurement.Value >= 1);

        var transport = new ScriptedTransport(_ => DeliveryResult.Success);
        await using var services = fixture.CreateServices(collection => collection.AddSingleton<IEventTransport>(transport));
        using var worker = ActivatorUtilities.CreateInstance<QueueForwardingWorker>(services);
        await worker.StartAsync(CancellationToken.None);
        try
        {
            using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            while (true)
            {
                await using var scope = services.CreateAsyncScope();
                var row = await scope.ServiceProvider.GetRequiredService<AgentDbContext>().QueuedEvents.AsNoTracking().SingleAsync(deadline.Token);
                if (row.Status == QueueStatus.Delivered) break;
                await Task.Delay(20, deadline.Token);
            }
        }
        finally { await worker.StopAsync(CancellationToken.None); }

        Assert.Contains(activities, activity => activity.OperationName == "queue.forward"
            && Equals(activity.GetTagItem("queue.transport"), DeliveryTransport.Rest.ToString())
            && Equals(activity.GetTagItem("queue.disposition"), DeliveryDisposition.Delivered.ToString()));
        Assert.Contains(measurements, measurement => measurement.Name == "queue.forwardings" && measurement.Value >= 1
            && measurement.Tags.Any(tag => tag.Key == "transport" && Equals(tag.Value, DeliveryTransport.Rest.ToString()))
            && measurement.Tags.Any(tag => tag.Key == "disposition" && Equals(tag.Value, DeliveryDisposition.Delivered.ToString())));
    }

    [Fact]
    public async Task DeadLetterCompletionIncrementsTheDeadLetterCounter()
    {
        AttachListeners();
        await SeedAsync();
        var transport = new ScriptedTransport(_ => new DeliveryResult(DeliveryDisposition.DeadLetter, "fixture-rejected"));
        await using var services = fixture.CreateServices(collection => collection.AddSingleton<IEventTransport>(transport));
        using var worker = ActivatorUtilities.CreateInstance<QueueForwardingWorker>(services);
        await worker.StartAsync(CancellationToken.None);
        try
        {
            using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            while (true)
            {
                await using var scope = services.CreateAsyncScope();
                var row = await scope.ServiceProvider.GetRequiredService<AgentDbContext>().QueuedEvents.AsNoTracking().SingleAsync(deadline.Token);
                if (row.Status == QueueStatus.DeadLetter) break;
                await Task.Delay(20, deadline.Token);
            }
        }
        finally { await worker.StopAsync(CancellationToken.None); }

        Assert.Contains(measurements, measurement => measurement.Name == "queue.dead_letters" && measurement.Value >= 1);
        Assert.Contains(activities, activity => activity.OperationName == "queue.forward"
            && Equals(activity.GetTagItem("queue.disposition"), DeliveryDisposition.DeadLetter.ToString()));
    }

    private async Task SeedAsync()
    {
        await using var scope = fixture.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<AgentDbContext>().QueuedEvents.ExecuteDeleteAsync(CancellationToken.None);
        var admission = scope.ServiceProvider.GetRequiredService<EventAdmission>();
        await admission.AdmitAsync(CanonicalPayloadTests.Valid() with { ExternalEventId = Guid.NewGuid().ToString() }, CancellationToken.None);
    }

    private sealed class ScriptedTransport(Func<DeliveryEnvelope, DeliveryResult> respond) : IEventTransport
    {
        public Task<DeliveryResult> DeliverAsync(DeliveryEnvelope envelope, CancellationToken cancellationToken) =>
            Task.FromResult(respond(envelope));
    }
}
