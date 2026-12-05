using System.Text.Json;
using FieldEventManagement.Agent.Delivery;
using FieldEventManagement.Agent.Ingestion;
using FieldEventManagement.Agent.Persistence;
using FieldEventManagement.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OpenIddict.Abstractions;

namespace FieldEventManagement.Agent.Tests;

[Trait("TestType", "Persistence")]
public sealed class QueueFailureCoverageTests(DurableQueueFixture fixture) : IClassFixture<DurableQueueFixture>
{
    [Theory]
    [InlineData("timeout", QueueStatus.Pending, "timeout")]
    [InlineData("network", QueueStatus.Pending, "network-unavailable")]
    [InlineData("server_error", QueueStatus.Pending, "machine-authentication")]
    [InlineData("temporarily_unavailable", QueueStatus.Pending, "machine-authentication")]
    [InlineData("invalid_client", QueueStatus.DeadLetter, "machine-authentication")]
    [InlineData("json", QueueStatus.DeadLetter, "invalid-stored-payload")]
    [InlineData("null-payload", QueueStatus.DeadLetter, "invalid-stored-payload")]
    [InlineData("broken-payload", QueueStatus.DeadLetter, "invalid-stored-payload")]
    public async Task ForwarderPersistsClassifiedFailuresAndRetainsTheOriginalReceipt(string fault, QueueStatus expected, string error)
    {
        var originalConcurrency = fixture.Options.MaxConcurrency;
        fixture.Options.MaxConcurrency = 1;
        try
        {
            Guid id;
            await using (var setup = fixture.Services.CreateAsyncScope())
            {
                var database = setup.ServiceProvider.GetRequiredService<AgentDbContext>();
                await database.QueuedEvents.ExecuteDeleteAsync(CancellationToken.None);
                var admitted = await setup.ServiceProvider.GetRequiredService<EventAdmission>().AdmitAsync(
                    CanonicalPayloadTests.Valid() with { ExternalEventId = Guid.NewGuid().ToString() }, CancellationToken.None);
                id = admitted.Receipt!.MessageId;
                if (fault is "null-payload" or "broken-payload")
                {
                    var stored = fault == "null-payload" ? "null" : "{";
                    await database.QueuedEvents.Where(value => value.MessageId == id).ExecuteUpdateAsync(setters => setters
                        .SetProperty(value => value.PayloadJson, stored).SetProperty(value => value.PayloadBytes, (long)stored.Length), CancellationToken.None);
                }
            }
            var transport = new FaultingTransport(fault);
            await using var services = fixture.CreateServices(collection => collection.AddSingleton<IEventTransport>(transport));
            using var worker = ActivatorUtilities.CreateInstance<QueueForwardingWorker>(services);
            using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            await worker.StartAsync(deadline.Token);
            try
            {
                while (true)
                {
                    await using var read = services.CreateAsyncScope();
                    var row = await read.ServiceProvider.GetRequiredService<AgentDbContext>().QueuedEvents.AsNoTracking()
                        .SingleAsync(value => value.MessageId == id, deadline.Token);
                    if (row.Status == expected && row.LastErrorCode == error) break;
                    await Task.Delay(10, deadline.Token);
                }
            }
            finally { await worker.StopAsync(CancellationToken.None); }
            await using var verification = services.CreateAsyncScope();
            var persisted = verification.ServiceProvider.GetRequiredService<AgentDbContext>();
            var final = await persisted.QueuedEvents.AsNoTracking().SingleAsync(value => value.MessageId == id, deadline.Token);
            Assert.Equal(1, final.Attempts);
            Assert.Null(final.LeaseOwner);
            Assert.Null(final.LeaseExpiresAtUtc);
            Assert.Null(final.DeliveredAtUtc);
            Assert.True(await persisted.IngestionReceipts.AnyAsync(value => value.MessageId == id, deadline.Token));
            Assert.Contains(await persisted.QueueAudits.Where(value => value.MessageId == id).ToListAsync(deadline.Token),
                value => value.Action == (expected == QueueStatus.Pending ? QueueAuditAction.RetryScheduled : QueueAuditAction.DeadLettered)
                    && value.ErrorCode == error && value.Attempt == 1);
            Assert.Equal(fault is "null-payload" or "broken-payload" ? 0 : 1, transport.Calls);
        }
        finally { fixture.Options.MaxConcurrency = originalConcurrency; }
    }

    private sealed class FaultingTransport(string fault) : IEventTransport
    {
        public int Calls { get; private set; }
        public Task<DeliveryResult> DeliverAsync(DeliveryEnvelope envelope, CancellationToken cancellationToken)
        {
            Calls++;
            Exception failure = fault switch
            {
                "timeout" => new OperationCanceledException(),
                "network" => new HttpRequestException("Controlled transport failure."),
                "json" => new JsonException("Controlled stored-payload failure."),
                _ => new OpenIddictExceptions.ProtocolException("Controlled identity failure.", fault)
            };
            return Task.FromException<DeliveryResult>(failure);
        }
    }
}
