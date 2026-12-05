using FieldEventManagement.Agent.Delivery;
using FieldEventManagement.Agent.Ingestion;
using FieldEventManagement.Agent.Operations;
using FieldEventManagement.Agent.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FieldEventManagement.Agent.Tests;

[Trait("TestType", "Persistence")]
public sealed class QueueDeliveryTests : IClassFixture<DurableQueueFixture>
{
    private readonly DurableQueueFixture fixture;
    public QueueDeliveryTests(DurableQueueFixture fixture) => this.fixture = fixture;

    [Fact]
    public async Task ExpiredLeaseIsRecoveredAndStaleOwnerCannotComplete()
    {
        await SeedAsync();
        var first = await ClaimAsync("first");
        Assert.Single(first);
        Assert.Empty(await ClaimAsync("second"));
        fixture.Clock.Advance(fixture.Options.LeaseDuration);
        // A second provider simulates reopening the durable store after process loss.
        await using var reopened = fixture.CreateServices();
        await using var scope = reopened.CreateAsyncScope();
        var store = scope.ServiceProvider.GetRequiredService<QueueDeliveryStore>();
        var recovered = Assert.Single(await store.ClaimAsync("second", 1, CancellationToken.None));
        Assert.Equal(first[0].MessageId, recovered.MessageId);
        Assert.Equal(2, recovered.Attempts);
        Assert.False(await CompleteAsync(recovered.MessageId, "first", DeliveryResult.Success));
        Assert.True(await CompleteAsync(recovered.MessageId, "second", DeliveryResult.Success));
    }

    [Fact]
    public async Task AbandonedFinalAttemptDeadLettersBeforeAnotherNetworkClaim()
    {
        var original = fixture.Options.MaxAttempts;
        fixture.Options.MaxAttempts = 1;
        try
        {
            await SeedAsync();
            var claimed = Assert.Single(await ClaimAsync("abandoned"));
            fixture.Clock.Advance(fixture.Options.LeaseDuration);
            Assert.Empty(await ClaimAsync("recovery"));
            await using var scope = fixture.Services.CreateAsyncScope();
            var database = scope.ServiceProvider.GetRequiredService<AgentDbContext>();
            var row = await database.QueuedEvents.SingleAsync(CancellationToken.None);
            Assert.Equal(claimed.MessageId, row.MessageId);
            Assert.Equal(QueueStatus.DeadLetter, row.Status);
            Assert.Equal(1, row.Attempts);
            Assert.Equal("attempts-exhausted", row.LastErrorCode);
            Assert.Null(row.LeaseOwner);
            Assert.Null(row.LeaseExpiresAtUtc);
            Assert.Contains(await database.QueueAudits.Where(value => value.MessageId == row.MessageId).ToListAsync(CancellationToken.None),
                value => value.Action == QueueAuditAction.DeadLettered && value.Actor == "recovery" && value.ErrorCode == "attempts-exhausted");
        }
        finally { fixture.Options.MaxAttempts = original; }
    }

    [Theory]
    [InlineData(DeliveryDisposition.Delivered, QueueStatus.Delivered, QueueAuditAction.Delivered)]
    [InlineData(DeliveryDisposition.Retry, QueueStatus.DeadLetter, QueueAuditAction.DeadLettered)]
    [InlineData(DeliveryDisposition.DeadLetter, QueueStatus.DeadLetter, QueueAuditAction.DeadLettered)]
    public async Task CompletionAtAttemptLimitPreservesSuccessAndAuditsTheOutcome(DeliveryDisposition disposition, QueueStatus expected, QueueAuditAction action)
    {
        var originalLimit = fixture.Options.MaxAttempts;
        fixture.Options.MaxAttempts = 1;
        try
        {
            await SeedAsync();
            var claimed = Assert.Single(await ClaimAsync("completion-owner"));
            Assert.True(await CompleteAsync(claimed.MessageId, "completion-owner", new(disposition, "completion-code")));
            await using var scope = fixture.Services.CreateAsyncScope();
            var database = scope.ServiceProvider.GetRequiredService<AgentDbContext>();
            var row = await database.QueuedEvents.AsNoTracking().SingleAsync(CancellationToken.None);
            Assert.Equal(expected, row.Status);
            Assert.Equal("completion-code", row.LastErrorCode);
            Assert.Null(row.LeaseOwner);
            Assert.Null(row.LeaseExpiresAtUtc);
            Assert.Equal(disposition == DeliveryDisposition.Delivered ? fixture.Clock.GetUtcNow() : (DateTimeOffset?)null, row.DeliveredAtUtc);
            var audit = Assert.Single(await database.QueueAudits.Where(value => value.MessageId == row.MessageId && value.Action == action).ToListAsync(CancellationToken.None));
            Assert.Equal("completion-owner", audit.Actor);
            Assert.Equal(1, audit.Attempt);
            Assert.Equal("completion-code", audit.ErrorCode);
        }
        finally { fixture.Options.MaxAttempts = originalLimit; }
    }

    [Fact]
    public async Task RetryAfterExhaustionAndReplayPreservePayloadIdentityAndAuditHistory()
    {
        fixture.Options.MaxAttempts = 2;
        await SeedAsync();
        var row = Assert.Single(await ClaimAsync("retry-one"));
        var delay = TimeSpan.FromMinutes(2);
        Assert.True(await CompleteAsync(row.MessageId, "retry-one", new(DeliveryDisposition.Retry, "http-429", delay)));
        Assert.Empty(await ClaimAsync("too-soon"));
        fixture.Clock.Advance(delay);
        var retried = Assert.Single(await ClaimAsync("retry-two"));
        Assert.Equal(row.MessageId, retried.MessageId);
        await CompleteAsync(row.MessageId, "retry-two", new(DeliveryDisposition.Retry, "http-503"));
        await using var scope = fixture.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<AgentDbContext>();
        var dead = await database.QueuedEvents.AsNoTracking().SingleAsync(CancellationToken.None);
        Assert.Equal(QueueStatus.DeadLetter, dead.Status);
        Assert.Equal(row.PayloadJson, dead.PayloadJson);
        var original = await database.IngestionReceipts.AsNoTracking().SingleAsync(value => value.MessageId == row.MessageId, CancellationToken.None);
        Assert.True(await scope.ServiceProvider.GetRequiredService<QueueMaintenance>().ReplayAsync(row.MessageId, "operator-one", CancellationToken.None));
        var replay = Assert.Single(await ClaimAsync("after-replay"));
        Assert.Equal(row.MessageId, replay.MessageId);
        Assert.Equal(1, replay.Attempts);
        Assert.Equal(row.PayloadJson, replay.PayloadJson);
        var receipt = await database.IngestionReceipts.AsNoTracking().SingleAsync(value => value.MessageId == row.MessageId, CancellationToken.None);
        Assert.Equal(original.PayloadHash, receipt.PayloadHash);
        Assert.Equal(original.AcceptedAtUtc, receipt.AcceptedAtUtc);
        Assert.Contains(await database.QueueAudits.AsNoTracking().ToListAsync(CancellationToken.None), audit =>
            audit.Action == QueueAuditAction.OperatorReplayed && audit.Actor == "operator-one" && audit.Attempt == 2);
        Assert.False(await scope.ServiceProvider.GetRequiredService<QueueMaintenance>().ReplayAsync(row.MessageId, "operator-one", CancellationToken.None));
        fixture.Options.MaxAttempts = 20;
    }

    [Fact]
    public async Task PoisonMessageDeadLettersAndOutstandingRowsSurviveCleanup()
    {
        await SeedAsync();
        var row = Assert.Single(await ClaimAsync("poison"));
        await CompleteAsync(row.MessageId, "poison", new(DeliveryDisposition.DeadLetter, "http-400"));
        fixture.Clock.Advance(TimeSpan.FromDays(8));
        await using var scope = fixture.Services.CreateAsyncScope();
        Assert.Equal(0, await scope.ServiceProvider.GetRequiredService<QueueMaintenance>().CleanupAsync(CancellationToken.None));
        var database = scope.ServiceProvider.GetRequiredService<AgentDbContext>();
        Assert.Equal(QueueStatus.DeadLetter, (await database.QueuedEvents.SingleAsync(CancellationToken.None)).Status);
        Assert.NotEmpty(await database.QueueAudits.ToListAsync(CancellationToken.None));
    }

    [Fact]
    public async Task WorkerStartupScanBoundedParallelismAndCancellationLeaveRecoverableWork()
    {
        await SeedAsync(5);
        var transport = new BlockingTransport();
        await using var services = fixture.CreateServices(collection => collection.AddSingleton<IEventTransport>(transport));
        using var worker = ActivatorUtilities.CreateInstance<QueueForwardingWorker>(services);
        await worker.StartAsync(CancellationToken.None);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await transport.TwoStarted.Task.WaitAsync(deadline.Token);
        Assert.Equal(fixture.Options.MaxConcurrency, transport.Maximum);
        await worker.StopAsync(deadline.Token);
        await using (var scope = services.CreateAsyncScope())
        {
            var rows = await scope.ServiceProvider.GetRequiredService<AgentDbContext>().QueuedEvents.AsNoTracking().ToListAsync(CancellationToken.None);
            Assert.Equal(2, rows.Count(value => value.Status == QueueStatus.Processing));
            Assert.Equal(3, rows.Count(value => value.Status == QueueStatus.Pending));
        }
        fixture.Clock.Advance(fixture.Options.LeaseDuration);
        Assert.Equal(2, (await ClaimAsync("restarted", 2)).Count);
    }

    [Fact]
    public async Task WorkerRecordsTemporaryFailureThenDeliversWithoutWakeup()
    {
        await SeedAsync();
        var transport = new RetryThenSuccessTransport();
        await using var services = fixture.CreateServices(collection => collection.AddSingleton<IEventTransport>(transport));
        using var worker = ActivatorUtilities.CreateInstance<QueueForwardingWorker>(services);
        await worker.StartAsync(CancellationToken.None);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while (true)
        {
            await using var scope = services.CreateAsyncScope();
            var row = await scope.ServiceProvider.GetRequiredService<AgentDbContext>().QueuedEvents.AsNoTracking().SingleAsync(deadline.Token);
            if (row.Status == QueueStatus.Delivered) break;
            fixture.Clock.Advance(TimeSpan.FromMilliseconds(100));
            await Task.Delay(20, deadline.Token);
        }
        await worker.StopAsync(deadline.Token);
        Assert.Equal(2, transport.Calls);
        Assert.Single(transport.Ids.Distinct());
    }

    private async Task SeedAsync(int count = 1)
    {
        await using var scope = fixture.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<AgentDbContext>().QueuedEvents.ExecuteDeleteAsync(CancellationToken.None);
        var admission = scope.ServiceProvider.GetRequiredService<EventAdmission>();
        for (var index = 0; index < count; index++)
            await admission.AdmitAsync(CanonicalPayloadTests.Valid() with { ExternalEventId = Guid.NewGuid().ToString() }, CancellationToken.None);
    }
    private async Task<List<QueuedEvent>> ClaimAsync(string owner, int count = 1)
    {
        await using var scope = fixture.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<QueueDeliveryStore>().ClaimAsync(owner, count, CancellationToken.None);
    }
    private async Task<bool> CompleteAsync(Guid id, string owner, DeliveryResult result)
    {
        await using var scope = fixture.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<QueueDeliveryStore>().CompleteAsync(id, owner, result, CancellationToken.None);
    }

    private sealed class BlockingTransport : IEventTransport
    {
        private int active;
        public int Maximum { get; private set; }
        public TaskCompletionSource TwoStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public async Task<DeliveryResult> DeliverAsync(FieldEventManagement.Contracts.DeliveryEnvelope envelope, CancellationToken cancellationToken)
        {
            var current = Interlocked.Increment(ref active);
            Maximum = Math.Max(Maximum, current);
            if (current == 2) TwoStarted.TrySetResult();
            try { await Task.Delay(Timeout.Infinite, cancellationToken); return DeliveryResult.Success; }
            finally { Interlocked.Decrement(ref active); }
        }
    }
    private sealed class RetryThenSuccessTransport : IEventTransport
    {
        public int Calls { get; private set; }
        public List<Guid> Ids { get; } = [];
        public Task<DeliveryResult> DeliverAsync(FieldEventManagement.Contracts.DeliveryEnvelope envelope, CancellationToken cancellationToken)
        {
            Calls++; Ids.Add(envelope.MessageId);
            return Task.FromResult(Calls == 1 ? new(DeliveryDisposition.Retry, "temporary") : DeliveryResult.Success);
        }
    }
}
