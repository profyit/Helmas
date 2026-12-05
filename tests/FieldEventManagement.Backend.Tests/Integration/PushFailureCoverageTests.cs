using System.Data.Common;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text.Json;
using FieldEventManagement.Backend.Features.Outbox;
using FieldEventManagement.Backend.Features.Push;
using FieldEventManagement.Backend.Features.Realtime;
using FieldEventManagement.Backend.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace FieldEventManagement.Backend.Tests.Integration;

[Trait("Category", "Integration")]
[Trait("TestType", "Integration")]
public sealed class PushFailureCoverageTests : IAsyncLifetime
{
    private readonly AcknowledgeDuringEligibility barrier = new();
    private readonly NotificationFixture fixture;
    public PushFailureCoverageTests() => fixture = new NotificationFixture { CommandInterceptor = barrier };
    public Task InitializeAsync() => fixture.InitializeAsync();
    public Task DisposeAsync() => fixture.DisposeAsync();

    [Fact]
    public async Task AbandonedFinalPushAttemptFailsWithoutReclaimingOrLosingItsPayload()
    {
        var row = await SeedDeliveryAsync();
        await using (var database = fixture.Database.CreateContext())
            await database.NotificationDeliveries.Where(value => value.Id == row.Id).ExecuteUpdateAsync(setters => setters
                .SetProperty(value => value.Stage, NotificationDeliveryStage.Processing)
                .SetProperty(value => value.Attempts, fixture.Outbox.MaxAttempts)
                .SetProperty(value => value.LeaseOwner, "abandoned-owner")
                .SetProperty(value => value.LeaseExpiresAtUtc, fixture.Clock.GetUtcNow().AddSeconds(-1)), CancellationToken.None);
        await using var scope = fixture.Services.CreateAsyncScope();
        Assert.Null(await scope.ServiceProvider.GetRequiredService<PushDeliveryStore>().ClaimAsync(CancellationToken.None));
        await using var verification = fixture.Database.CreateContext();
        var failed = await verification.NotificationDeliveries.SingleAsync(value => value.Id == row.Id, CancellationToken.None);
        Assert.Equal(NotificationDeliveryStage.Failed, failed.Stage);
        Assert.Equal(fixture.Outbox.MaxAttempts, failed.Attempts);
        Assert.Equal("attempts-exhausted", failed.LastErrorCode);
        Assert.Null(failed.LeaseOwner);
        Assert.Null(failed.LeaseExpiresAtUtc);
        Assert.Equal(row.NotificationId, failed.NotificationId);
        Assert.True(await verification.UserNotifications.AnyAsync(value => value.Id == row.NotificationId, CancellationToken.None));
        Assert.Empty(fixture.Sender.Calls);
    }

    [Fact]
    public async Task TransientPushFailureAtTheFinalAttemptIsTerminal()
    {
        var row = await SeedDeliveryAsync();
        fixture.Outbox.MaxAttempts = 1;
        await using var scope = fixture.Services.CreateAsyncScope();
        var store = scope.ServiceProvider.GetRequiredService<PushDeliveryStore>();
        var claimed = await store.ClaimAsync(CancellationToken.None);
        Assert.NotNull(claimed);
        Assert.True(await store.CompleteAsync(claimed, new PushSendResult(PushOutcome.Retry, "provider-unavailable"), CancellationToken.None));
        Assert.Null(await store.ClaimAsync(CancellationToken.None));
        await using var database = fixture.Database.CreateContext();
        var failed = await database.NotificationDeliveries.SingleAsync(value => value.Id == row.Id, CancellationToken.None);
        Assert.Equal(NotificationDeliveryStage.Failed, failed.Stage);
        Assert.Equal("provider-unavailable", failed.LastErrorCode);
        Assert.Equal(1, failed.Attempts);
        Assert.Null(failed.LeaseOwner);
        Assert.Null(failed.ProviderAcceptedAtUtc);
    }

    [Fact]
    public async Task ExcessiveProviderRetryDelaySaturatesWithoutOverflowingOrAcknowledging()
    {
        var row = await SeedDeliveryAsync();
        await using var scope = fixture.Services.CreateAsyncScope();
        var store = scope.ServiceProvider.GetRequiredService<PushDeliveryStore>();
        var claimed = await store.ClaimAsync(CancellationToken.None);
        Assert.NotNull(claimed);
        Assert.True(await store.CompleteAsync(claimed, new PushSendResult(PushOutcome.Retry, "provider-rate-limit", TimeSpan.MaxValue), CancellationToken.None));
        await using var database = fixture.Database.CreateContext();
        var deferred = await database.NotificationDeliveries.SingleAsync(value => value.Id == row.Id, CancellationToken.None);
        Assert.Equal(DateTimeOffset.MaxValue, deferred.NextAttemptAtUtc);
        Assert.Equal(NotificationDeliveryStage.Pending, deferred.Stage);
        Assert.Null(deferred.LeaseOwner);
        Assert.Null(deferred.ProviderAcceptedAtUtc);
        Assert.Null(await store.ClaimAsync(CancellationToken.None));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("unsupported-audience")]
    public async Task OutboxRetainsFailedWorkAndCompletesItAfterThePayloadIsRepaired(string? audience)
    {
        var row = new OutboxMessage
        {
            WorkKind = OutboxWorkKind.LiveInvalidation,
            OperationId = Guid.NewGuid(),
            Audience = audience,
            NextAttemptAtUtc = fixture.Clock.GetUtcNow()
        };
        row.PayloadJson = JsonSerializer.Serialize(new EventInvalidation(row.OperationId, null, InvalidationKind.EventChanged));
        await using (var setup = fixture.Database.CreateContext())
        {
            setup.OutboxMessages.Add(row);
            await setup.SaveChangesAsync(CancellationToken.None);
        }
        fixture.Outbox.ScanInterval = TimeSpan.FromMilliseconds(10);
        fixture.Outbox.RetryBaseDelay = fixture.Outbox.RetryMaxDelay = TimeSpan.FromHours(1);
        using var worker = ActivatorUtilities.CreateInstance<OutboxWorker>(fixture.Services);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await worker.StartAsync(deadline.Token);
        try
        {
            while (true)
            {
                await using var database = fixture.Database.CreateContext();
                var current = await database.OutboxMessages.AsNoTracking().SingleAsync(value => value.Id == row.Id, deadline.Token);
                if (current.Stage == OutboxStage.Pending && current.LastErrorCode == nameof(InvalidOperationException))
                {
                    Assert.Equal(1, current.Attempts);
                    Assert.Equal(row.PayloadJson, current.PayloadJson);
                    Assert.Null(current.LeaseOwner);
                    Assert.Null(current.ProcessedAtUtc);
                    await database.OutboxMessages.Where(value => value.Id == row.Id).ExecuteUpdateAsync(setters => setters
                        .SetProperty(value => value.Audience, "dispatchers").SetProperty(value => value.NextAttemptAtUtc, fixture.Clock.GetUtcNow()), deadline.Token);
                    break;
                }
                await Task.Delay(10, deadline.Token);
            }
            while (true)
            {
                await using var database = fixture.Database.CreateContext();
                var current = await database.OutboxMessages.AsNoTracking().SingleAsync(value => value.Id == row.Id, deadline.Token);
                if (current.Stage == OutboxStage.Completed)
                {
                    Assert.Equal(2, current.Attempts);
                    Assert.NotNull(current.ProcessedAtUtc);
                    Assert.Null(current.LastErrorCode);
                    Assert.Equal(row.PayloadJson, current.PayloadJson);
                    break;
                }
                await Task.Delay(10, deadline.Token);
            }
        }
        finally { await worker.StopAsync(CancellationToken.None); }
    }

    [Theory]
    [InlineData("network", NotificationDeliveryStage.Pending, "transport-failed")]
    [InlineData("timeout", NotificationDeliveryStage.Pending, "transport-failed")]
    [InlineData("socket", NotificationDeliveryStage.Pending, "transport-failed")]
    [InlineData("crypto", NotificationDeliveryStage.Failed, "invalid-protected-subscription")]
    public async Task WorkerPersistsTransportAndProtectedDataFailures(string fault, NotificationDeliveryStage stage, string error)
    {
        var row = await SeedDeliveryAsync();
        fixture.Outbox.ScanInterval = TimeSpan.FromMilliseconds(10);
        fixture.Outbox.RetryBaseDelay = fixture.Outbox.RetryMaxDelay = TimeSpan.FromHours(1);
        fixture.Sender.Handler = (_, _, _) => Task.FromException<PushSendResult>(fault switch
        {
            "network" => new HttpRequestException("Controlled provider failure."),
            "timeout" => new OperationCanceledException(),
            "socket" => new SocketException((int)SocketError.ConnectionReset),
            _ => new CryptographicException("Controlled protected-data failure.")
        });
        using var worker = ActivatorUtilities.CreateInstance<PushDeliveryWorker>(fixture.Services);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await worker.StartAsync(deadline.Token);
        try
        {
            while (true)
            {
                await using var database = fixture.Database.CreateContext();
                var current = await database.NotificationDeliveries.AsNoTracking().SingleAsync(value => value.Id == row.Id, deadline.Token);
                if (current.Stage == stage && current.LastErrorCode == error)
                {
                    Assert.Equal(1, current.Attempts);
                    Assert.Null(current.LeaseOwner);
                    Assert.Null(current.LeaseExpiresAtUtc);
                    Assert.Null(current.ProviderAcceptedAtUtc);
                    if (stage == NotificationDeliveryStage.Pending) Assert.True(current.NextAttemptAtUtc > fixture.Clock.GetUtcNow().AddMinutes(59));
                    break;
                }
                await Task.Delay(10, deadline.Token);
            }
        }
        finally { await worker.StopAsync(CancellationToken.None); }
        Assert.Single(fixture.Sender.Calls);
    }

    [Fact]
    public async Task ShutdownDuringProviderSendLeavesItsLeaseRecoverable()
    {
        var row = await SeedDeliveryAsync();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Sender.Handler = async (_, _, token) =>
        {
            started.TrySetResult();
            await Task.Delay(Timeout.Infinite, token);
            throw new InvalidOperationException("Cancelled provider work cannot finish successfully.");
        };
        using var worker = ActivatorUtilities.CreateInstance<PushDeliveryWorker>(fixture.Services);
        await worker.StartAsync(CancellationToken.None);
        try { await started.Task.WaitAsync(TimeSpan.FromSeconds(10)); }
        finally { await worker.StopAsync(CancellationToken.None); }
        await using var database = fixture.Database.CreateContext();
        var retained = await database.NotificationDeliveries.AsNoTracking().SingleAsync(value => value.Id == row.Id, CancellationToken.None);
        Assert.Equal(NotificationDeliveryStage.Processing, retained.Stage);
        Assert.NotNull(retained.LeaseOwner);
        Assert.NotNull(retained.LeaseExpiresAtUtc);
        Assert.Null(retained.ProviderAcceptedAtUtc);
    }

    [Fact]
    public async Task AckCommittedDuringEligibilityPreventsTheProviderSend()
    {
        var row = await SeedDeliveryAsync();
        await using var scope = fixture.Services.CreateAsyncScope();
        var store = scope.ServiceProvider.GetRequiredService<PushDeliveryStore>();
        var claimed = await store.ClaimAsync(CancellationToken.None);
        Assert.NotNull(claimed);
        barrier.Action = async () =>
        {
            await using var database = fixture.Database.CreateContext();
            await database.UserNotifications.Where(value => value.Id == row.NotificationId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(value => value.AcknowledgedAtUtc, fixture.Clock.GetUtcNow()), CancellationToken.None);
        };
        var result = await scope.ServiceProvider.GetRequiredService<PushDelivery>().SendAsync(claimed, CancellationToken.None);
        Assert.Equal(PushOutcome.Suppressed, result.Outcome);
        Assert.Equal("acknowledged", result.ErrorCode);
        Assert.Equal(1, barrier.Calls);
        Assert.Empty(fixture.Sender.Calls);
        Assert.True(await store.CompleteAsync(claimed, result, CancellationToken.None));
        await using var verification = fixture.Database.CreateContext();
        Assert.Equal(NotificationDeliveryStage.Disabled,
            (await verification.NotificationDeliveries.SingleAsync(value => value.Id == row.Id, CancellationToken.None)).Stage);
    }

    private async Task<NotificationDelivery> SeedDeliveryAsync()
    {
        var seed = await fixture.SeedAsync(fixture.TechnicianId);
        var principal = await fixture.SessionAsync(fixture.TechnicianId, "Technician");
        var subscription = await fixture.SubscriptionAsync(principal, Guid.NewGuid().ToString("N"));
        await using var database = fixture.Database.CreateContext();
        var row = new NotificationDelivery
        {
            NotificationId = seed.Notification,
            SubscriptionId = subscription.Id,
            UserId = fixture.TechnicianId,
            NextAttemptAtUtc = fixture.Clock.GetUtcNow()
        };
        database.NotificationDeliveries.Add(row);
        await database.SaveChangesAsync(CancellationToken.None);
        return row;
    }

    private sealed class AcknowledgeDuringEligibility : DbCommandInterceptor
    {
        public Func<Task>? Action { get; set; }
        public int Calls;
        public override async ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command, CommandExecutedEventData eventData,
            DbDataReader result, CancellationToken cancellationToken = default)
        {
            if (Action is { } action && command.CommandText.Contains("FROM [AspNetUsers]", StringComparison.Ordinal)
                && Interlocked.CompareExchange(ref Calls, 1, 0) == 0) await action();
            return result;
        }
    }
}
