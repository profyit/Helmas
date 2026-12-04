using System.Data.Common;
using FieldEventManagement.Backend.Features.Outbox;
using FieldEventManagement.Backend.Features.Push;
using FieldEventManagement.Backend.Features.Realtime;
using FieldEventManagement.Backend.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace FieldEventManagement.Backend.Tests.Integration;

[Trait("Category", "Integration")]
[Trait("TestType", "Integration")]
public sealed class WorkerRecoveryTests
{
    [Theory]
    [InlineData("outbox")]
    [InlineData("push")]
    [InlineData("presence")]
    public async Task RetryExhaustionRetainsTheWorkerAndPollingRecovers(string kind)
    {
        var failure = new ExhaustOnce();
        await using var fixture = new NotificationFixture { CommandInterceptor = failure };
        await fixture.InitializeAsync();
        var seeded = await fixture.SeedAsync(fixture.TechnicianId);
        var principal = await fixture.SessionAsync(fixture.TechnicianId, "Technician");
        var subscription = await fixture.SubscriptionAsync(principal, "recovery");
        if (kind == "presence")
            fixture.Services.GetRequiredService<EventConnections>().Add("recovery", principal);
        if (kind == "push")
        {
            await using var setup = fixture.Database.CreateContext();
            setup.NotificationDeliveries.Add(new()
            {
                NotificationId = seeded.Notification,
                SubscriptionId = subscription.Id,
                UserId = fixture.TechnicianId,
                NextAttemptAtUtc = fixture.Clock.GetUtcNow()
            });
            await setup.SaveChangesAsync(CancellationToken.None);
        }
        fixture.Outbox.ScanInterval = TimeSpan.FromMilliseconds(10);
        var scopes = fixture.Services.GetRequiredService<IServiceScopeFactory>();
        using BackgroundService worker = kind switch
        {
            "outbox" => new OutboxWorker(scopes, Options.Create(fixture.Outbox), fixture.Clock, NullLogger<OutboxWorker>.Instance),
            "push" => new PushDeliveryWorker(scopes, Options.Create(fixture.Outbox), fixture.Clock, NullLogger<PushDeliveryWorker>.Instance),
            _ => new PresenceMonitor(scopes, Options.Create(new PresenceOptions { RefreshInterval = TimeSpan.FromMilliseconds(10) }), fixture.Clock, NullLogger<PresenceMonitor>.Instance)
        };
        failure.Armed = true;
        await worker.StartAsync(CancellationToken.None);
        try
        {
            await failure.Recovered.Task.WaitAsync(TimeSpan.FromSeconds(10));
            using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            while (true)
            {
                await using var database = fixture.Database.CreateContext();
                var completed = kind switch
                {
                    "outbox" => await database.OutboxMessages.AnyAsync(value => value.Id == seeded.Work
                        && value.Stage == OutboxStage.Completed && value.ProcessedAtUtc != null, deadline.Token)
                        && await database.NotificationDeliveries.AnyAsync(value => value.NotificationId == seeded.Notification
                            && value.SubscriptionId == subscription.Id, deadline.Token),
                    "push" => await database.NotificationDeliveries.AnyAsync(value => value.NotificationId == seeded.Notification
                        && value.Stage == NotificationDeliveryStage.Sent && value.ProviderAcceptedAtUtc != null, deadline.Token),
                    _ => fixture.Hub.PresenceChanges > 0
                };
                if (completed) break;
                await Task.Delay(TimeSpan.FromMilliseconds(10), deadline.Token);
            }
            if (kind == "push") Assert.Contains(fixture.Sender.Calls,
                call => call.Subscription == subscription.Id && call.Notification == seeded.Notification);
            if (kind == "presence")
            {
                await using var scope = fixture.Services.CreateAsyncScope();
                Assert.Contains(fixture.TechnicianId, await scope.ServiceProvider.GetRequiredService<PresencePublisher>().OnlineUsersAsync(deadline.Token));
            }
            Assert.Equal(1, failure.Failures);
            Assert.NotNull(worker.ExecuteTask);
            Assert.False(worker.ExecuteTask.IsCompleted);
        }
        finally { await worker.StopAsync(CancellationToken.None); }
    }

    private sealed class ExhaustOnce : DbCommandInterceptor
    {
        public bool Armed { get; set; }
        public int Failures;
        public TaskCompletionSource Recovered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData,
            InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            if (Armed && Interlocked.CompareExchange(ref Failures, 1, 0) == 0)
                throw new RetryLimitExceededException("Injected exhausted storage retries.");
            return ValueTask.FromResult(result);
        }
        public override ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command, CommandExecutedEventData eventData,
            DbDataReader result, CancellationToken cancellationToken = default)
        {
            if (Armed && Failures == 1) Recovered.TrySetResult();
            return ValueTask.FromResult(result);
        }
    }
}
