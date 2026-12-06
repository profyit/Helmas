using System.Data.Common;
using FieldEventManagement.Agent.Delivery;
using FieldEventManagement.Agent.Ingestion;
using FieldEventManagement.Agent.Operations;
using FieldEventManagement.Agent.Persistence;
using FieldEventManagement.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace FieldEventManagement.Agent.Tests;

[Trait("TestType", "Persistence")]
public sealed class QueueStorageRecoveryTests(DurableQueueFixture fixture) : IClassFixture<DurableQueueFixture>
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task WorkerRetriesStorageFailureAndCompletesTheOriginalWork(bool cleanup, bool wrapped)
    {
        Guid id;
        await using (var setup = fixture.Services.CreateAsyncScope())
        {
            var database = setup.ServiceProvider.GetRequiredService<AgentDbContext>();
            await database.QueuedEvents.ExecuteDeleteAsync(CancellationToken.None);
            var admission = await setup.ServiceProvider.GetRequiredService<EventAdmission>().AdmitAsync(
                CanonicalPayloadTests.Valid() with { ExternalEventId = Guid.NewGuid().ToString() }, CancellationToken.None);
            id = admission.Receipt!.MessageId;
            if (cleanup) await database.QueuedEvents.Where(value => value.MessageId == id).ExecuteUpdateAsync(setters => setters
                .SetProperty(value => value.Status, QueueStatus.Delivered)
                .SetProperty(value => value.DeliveredAtUtc, fixture.Clock.GetUtcNow() - fixture.Options.DeliveredPayloadRetention - TimeSpan.FromDays(1)), CancellationToken.None);
        }
        var failure = new FirstQueueCommandFailure(wrapped);
        var originalInterval = fixture.Options.CleanupInterval;
        fixture.Options.CleanupInterval = TimeSpan.FromMilliseconds(20);
        try
        {
            await using var services = fixture.CreateServices(collection =>
            {
                collection.AddDbContext<AgentDbContext>(options => options.AddInterceptors(failure));
                collection.AddSingleton<IEventTransport, AcceptingTransport>();
            });
            using BackgroundService worker = cleanup ? ActivatorUtilities.CreateInstance<QueueCleanupWorker>(services)
                : ActivatorUtilities.CreateInstance<QueueForwardingWorker>(services);
            using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            await worker.StartAsync(deadline.Token);
            try
            {
                while (true)
                {
                    await using var read = fixture.Services.CreateAsyncScope();
                    var database = read.ServiceProvider.GetRequiredService<AgentDbContext>();
                    var row = await database.QueuedEvents.AsNoTracking().SingleOrDefaultAsync(value => value.MessageId == id, deadline.Token);
                    if (cleanup ? row is null : row?.Status == QueueStatus.Delivered) break;
                    await Task.Delay(10, deadline.Token);
                }
            }
            finally { await worker.StopAsync(CancellationToken.None); }
            Assert.Equal(1, failure.Failures);
            await using var verification = fixture.Services.CreateAsyncScope();
            var persisted = verification.ServiceProvider.GetRequiredService<AgentDbContext>();
            Assert.True(await persisted.IngestionReceipts.AnyAsync(value => value.MessageId == id, deadline.Token));
            if (!cleanup)
            {
                var delivered = await persisted.QueuedEvents.SingleAsync(value => value.MessageId == id, deadline.Token);
                Assert.Equal(1, delivered.Attempts);
                Assert.NotNull(delivered.DeliveredAtUtc);
                Assert.Null(delivered.LeaseOwner);
                Assert.True(await persisted.QueueAudits.AnyAsync(value => value.MessageId == id && value.Action == QueueAuditAction.Delivered, deadline.Token));
            }
        }
        finally { fixture.Options.CleanupInterval = originalInterval; }
    }

    private sealed class AcceptingTransport : IEventTransport
    {
        public Task<DeliveryResult> DeliverAsync(DeliveryEnvelope envelope, CancellationToken cancellationToken) =>
            Task.FromResult(new DeliveryResult(DeliveryDisposition.Delivered));
    }

    private sealed class FirstQueueCommandFailure(bool wrapped) : DbCommandInterceptor
    {
        public int Failures;
        private void FailOnce(DbCommand command)
        {
            if (command.CommandText.Contains("QueuedEvents", StringComparison.Ordinal)
                && Interlocked.CompareExchange(ref Failures, 1, 0) == 0)
            {
                var failure = new IOException("Controlled transient storage failure.");
                if (wrapped) throw new InvalidOperationException("Provider failure.", failure);
                throw failure;
            }
        }
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData,
            InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            FailOnce(command);
            return ValueTask.FromResult(result);
        }
        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command, CommandEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            FailOnce(command);
            return ValueTask.FromResult(result);
        }
    }
}
