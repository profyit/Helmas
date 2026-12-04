using FieldEventManagement.Backend.Features.Outbox;
using FieldEventManagement.Backend.Features.Realtime;
using FieldEventManagement.Backend.Infrastructure;
using FieldEventManagement.Backend.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace FieldEventManagement.Backend.Tests.Integration;

[Trait("Category", "Integration")]
[Trait("TestType", "Integration")]
public sealed class OutboxPersistenceTests(SqlDatabaseFixture fixture) : IClassFixture<SqlDatabaseFixture>
{
    private static OutboxOptions Settings() => new()
    {
        MaxAttempts = 2,
        ScanInterval = TimeSpan.FromSeconds(1),
        SendTimeout = TimeSpan.FromSeconds(5),
        LeaseDuration = TimeSpan.FromSeconds(30),
        RetryBaseDelay = TimeSpan.FromSeconds(1),
        RetryMaxDelay = TimeSpan.FromMinutes(1)
    };

    [Fact]
    public async Task ExpiredClaimsRecoverAndStaleOwnerCannotComplete()
    {
        var clock = new AuthenticationClock();
        await SeedAsync(clock);
        await using var first = fixture.CreateContext();
        await using var second = fixture.CreateContext();
        var options = Options.Create(Settings());
        var owner = new OutboxStore(first, options, clock);
        var other = new OutboxStore(second, options, clock);
        var claimed = await owner.ClaimAsync(CancellationToken.None);
        Assert.NotNull(claimed);
        Assert.Null(await other.ClaimAsync(CancellationToken.None));
        clock.Advance(options.Value.LeaseDuration);
        var recovered = await other.ClaimAsync(CancellationToken.None);
        Assert.NotNull(recovered);
        Assert.Equal(claimed.Id, recovered.Id);
        Assert.NotEqual(claimed.LeaseOwner, recovered.LeaseOwner);
        Assert.False(await owner.CompleteAsync(claimed, null, CancellationToken.None));
        Assert.True(await other.CompleteAsync(recovered, null, CancellationToken.None));
        var persisted = await second.OutboxMessages.AsNoTracking().SingleAsync(value => value.Id == claimed.Id, CancellationToken.None);
        Assert.Equal(OutboxStage.Completed, persisted.Stage);
        Assert.Equal(2, persisted.Attempts);
        Assert.NotNull(persisted.ProcessedAtUtc);
    }

    [Fact]
    public async Task TransientFailureIsScheduledAndExhaustedCrashRetainsDeadLetterPayload()
    {
        var clock = new AuthenticationClock();
        await SeedAsync(clock);
        await using var database = fixture.CreateContext();
        var options = Options.Create(Settings());
        var store = new OutboxStore(database, options, clock);
        var first = await store.ClaimAsync(CancellationToken.None);
        Assert.NotNull(first);
        Assert.True(await store.CompleteAsync(first, "temporary-send-failure", CancellationToken.None));
        Assert.Null(await store.ClaimAsync(CancellationToken.None));
        clock.Advance(options.Value.RetryBaseDelay);
        var retry = await store.ClaimAsync(CancellationToken.None);
        Assert.NotNull(retry);
        clock.Advance(options.Value.LeaseDuration);
        Assert.Null(await store.ClaimAsync(CancellationToken.None));
        var dead = await database.OutboxMessages.AsNoTracking().SingleAsync(value => value.Id == first.Id, CancellationToken.None);
        Assert.Equal(OutboxStage.DeadLetter, dead.Stage);
        Assert.Equal(first.PayloadJson, dead.PayloadJson);
        Assert.Equal("attempts-exhausted", dead.LastErrorCode);
    }

    private async Task SeedAsync(TimeProvider clock)
    {
        await using var database = fixture.CreateContext();
        await database.OutboxMessages.ExecuteUpdateAsync(setters => setters.SetProperty(value => value.Stage, OutboxStage.Completed), CancellationToken.None);
        database.OutboxMessages.Add(new()
        {
            WorkKind = OutboxWorkKind.LiveInvalidation,
            OperationId = Guid.CreateVersion7(),
            Audience = "dispatchers",
            PayloadJson = "{\"kind\":\"EventCreated\"}",
            NextAttemptAtUtc = clock.GetUtcNow()
        });
        await database.SaveChangesAsync(CancellationToken.None);
    }
}
