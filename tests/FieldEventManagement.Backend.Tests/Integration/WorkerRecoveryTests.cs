using System.Data.Common;
using FieldEventManagement.Backend.Features.Outbox;
using FieldEventManagement.Backend.Features.Push;
using FieldEventManagement.Backend.Features.Realtime;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace FieldEventManagement.Backend.Tests.Integration;

[Trait("Category", "Integration")]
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
        var principal = await fixture.SessionAsync(fixture.TechnicianId, "Technician");
        fixture.Services.GetRequiredService<EventConnections>().Add("recovery", principal);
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
