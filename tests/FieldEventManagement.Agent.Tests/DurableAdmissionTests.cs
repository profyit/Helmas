using FieldEventManagement.Agent.Ingestion;
using FieldEventManagement.Agent.Operations;
using FieldEventManagement.Agent.Persistence;
using FieldEventManagement.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FieldEventManagement.Agent.Tests;

[Trait("TestType", "Persistence")]
public sealed class DurableAdmissionTests : IClassFixture<DurableQueueFixture>
{
    private readonly DurableQueueFixture fixture;
    public DurableAdmissionTests(DurableQueueFixture fixture) => this.fixture = fixture;

    [Fact]
    public async Task ConcurrentAdmissionHasOneIdentityAndResolvesDuplicatesBeforeFullCapacity()
    {
        await ClearPayloadsAsync();
        fixture.Options.MaxOutstandingPayloadBytes = 65536;
        fixture.Options.MaxOutstandingItems = 1;
        var payload = CanonicalPayloadTests.Valid() with { ExternalEventId = Guid.NewGuid().ToString() };
        var results = await Task.WhenAll(Enumerable.Range(0, 12).Select(_ => Task.Run(() => AdmitAsync(payload))));
        Assert.All(results, result => Assert.Equal(AdmissionDisposition.Accepted, result.Disposition));
        Assert.Single(results.Select(result => result.Receipt!.MessageId).Distinct());
        Assert.Equal(7, results[0].Receipt!.MessageId.Version);
        var conflict = await AdmitAsync(payload with { Title = "Changed" });
        Assert.Equal(AdmissionDisposition.Conflict, conflict.Disposition);
        Assert.Equal(AdmissionDisposition.Unavailable, (await AdmitAsync(payload with { ExternalEventId = Guid.NewGuid().ToString() })).Disposition);
    }

    [Fact]
    public async Task ConcurrentDistinctIdentitiesCannotOverrunRowCapacity()
    {
        await ClearPayloadsAsync();
        fixture.Options.MaxOutstandingItems = 2;
        fixture.Options.MaxOutstandingPayloadBytes = 65536;
        var results = await Task.WhenAll(Enumerable.Range(0, 12).Select(_ => Task.Run(() =>
            AdmitAsync(CanonicalPayloadTests.Valid() with { ExternalEventId = Guid.NewGuid().ToString() }))));
        Assert.Equal(2, results.Count(value => value.Disposition == AdmissionDisposition.Accepted));
        Assert.Equal(10, results.Count(value => value.Disposition == AdmissionDisposition.Unavailable));
        await using var scope = fixture.Services.CreateAsyncScope();
        Assert.Equal(2, await scope.ServiceProvider.GetRequiredService<AgentDbContext>().QueuedEvents.CountAsync(CancellationToken.None));
    }

    [Fact]
    public async Task AtomicByteCapacityAndStorageFailuresNeverInsertReceipts()
    {
        await ClearPayloadsAsync();
        fixture.Options.MaxOutstandingItems = 100;
        var template = CanonicalPayloadTests.Valid() with { ExternalEventId = "bytes-00" };
        var bytes = System.Text.Encoding.UTF8.GetByteCount(CanonicalPayload.Serialize(template));
        fixture.Options.MaxOutstandingPayloadBytes = bytes;
        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(index => Task.Run(() => AdmitAsync(template with { ExternalEventId = $"bytes-{index:00}" }))));
        Assert.Single(results, result => result.Disposition == AdmissionDisposition.Accepted);
        await using var scope = fixture.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<AgentDbContext>();
        Assert.Equal(1, await database.QueuedEvents.CountAsync(CancellationToken.None));
        fixture.Options.MaxOutstandingPayloadBytes = 65536;
        fixture.Storage.Bytes = fixture.Options.MaxStorageBytes;
        Assert.Equal("storage-watermark", (await AdmitAsync(template with { ExternalEventId = "storage" })).Reason);
        fixture.Storage.Bytes = 0;
        fixture.Storage.FreeBytes = 0;
        Assert.Equal("free-space-watermark", (await AdmitAsync(template with { ExternalEventId = "space" })).Reason);
        fixture.Storage.FreeBytes = long.MaxValue;
        fixture.Storage.Throw = true;
        await Assert.ThrowsAsync<IOException>(() => AdmitAsync(template with { ExternalEventId = "failure" }));
        fixture.Storage.Throw = false;
        Assert.False(await database.IngestionReceipts.AnyAsync(value => value.ExternalEventId == "failure", CancellationToken.None));
    }

    [Fact]
    public async Task DeliveredCleanupKeepsTombstonesAndOutstandingPayloadsAcrossReopen()
    {
        await ClearPayloadsAsync();
        fixture.Options.MaxOutstandingItems = 100;
        fixture.Options.MaxOutstandingPayloadBytes = 65536;
        var payload = CanonicalPayloadTests.Valid() with { ExternalEventId = "cleanup-" + Guid.NewGuid() };
        var accepted = await AdmitAsync(payload);
        await using (var scope = fixture.Services.CreateAsyncScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<AgentDbContext>();
            var row = await database.QueuedEvents.SingleAsync(value => value.MessageId == accepted.Receipt!.MessageId, CancellationToken.None);
            row.Status = QueueStatus.Delivered;
            row.DeliveredAtUtc = fixture.Clock.GetUtcNow() - fixture.Options.DeliveredPayloadRetention - TimeSpan.FromSeconds(1);
            await database.SaveChangesAsync(CancellationToken.None);
            await AdmitAsync(payload with { ExternalEventId = "pending-" + Guid.NewGuid() });
            Assert.Equal(1, await scope.ServiceProvider.GetRequiredService<QueueMaintenance>().CleanupAsync(CancellationToken.None));
            Assert.Single(await database.QueuedEvents.AsNoTracking().ToListAsync(CancellationToken.None));
        }
        await using var reopened = fixture.CreateServices();
        await using var restart = reopened.CreateAsyncScope();
        var duplicate = await restart.ServiceProvider.GetRequiredService<EventAdmission>().AdmitAsync(payload, CancellationToken.None);
        Assert.Equal(accepted.Receipt, duplicate.Receipt);
    }

    private async Task<AdmissionResult> AdmitAsync(EventPayload payload)
    {
        await using var scope = fixture.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<EventAdmission>().AdmitAsync(payload, CancellationToken.None);
    }

    private async Task ClearPayloadsAsync()
    {
        await using var scope = fixture.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<AgentDbContext>().QueuedEvents.ExecuteDeleteAsync(CancellationToken.None);
    }
}
