using System.Data.Common;
using FieldEventManagement.Backend.Authentication;
using FieldEventManagement.Backend.Features.Push;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace FieldEventManagement.Backend.Tests.Integration;

[Trait("Category", "Integration")]
[Trait("TestType", "Integration")]
public sealed class PushConcurrencyTests
{
    [Fact]
    public async Task ConcurrentLogoutCleanupAndEnrollmentBothCompleteWithAnEligibleBinding()
    {
        await using var fixture = new NotificationFixture();
        await fixture.InitializeAsync();
        var first = await fixture.SessionAsync(fixture.DispatcherId, "Dispatcher");
        var second = await fixture.SessionAsync(fixture.DispatcherId, "Dispatcher");
        var subscription = await fixture.SubscriptionAsync(first, "simultaneous-binding");
        await using var revoker = fixture.Services.CreateAsyncScope();
        var firstSessions = revoker.ServiceProvider.GetRequiredService<HumanSessions>();
        var oldSession = await firstSessions.FindEligibleAsync(first, CancellationToken.None);
        Assert.NotNull(oldSession);
        await firstSessions.RevokeAsync(first, CancellationToken.None);
        await using var enrolling = fixture.Services.CreateAsyncScope();
        var newSession = await enrolling.ServiceProvider.GetRequiredService<HumanSessions>().FindEligibleAsync(second, CancellationToken.None);
        Assert.NotNull(newSession);
        var cleanup = revoker.ServiceProvider.GetRequiredService<PushSubscriptions>().RevokeAsync(oldSession, null, CancellationToken.None);
        var enrollment = enrolling.ServiceProvider.GetRequiredService<PushSubscriptions>()
            .EnrollAsync(newSession, PushTestData.Enrollment("simultaneous-binding"), CancellationToken.None);
        await Task.WhenAll(cleanup, enrollment);
        Assert.Equal(EnrollmentOutcome.Enrolled, (await enrollment).Outcome);
        await using var database = fixture.Database.CreateContext();
        Assert.True((await database.PushSubscriptions.SingleAsync(value => value.Id == subscription.Id, CancellationToken.None)).IsEnabled);
        Assert.True(await enrolling.ServiceProvider.GetRequiredService<PushSubscriptions>().EligibleAsync(subscription.Id, fixture.DispatcherId, CancellationToken.None));
    }

    [Fact]
    public async Task RevocationProtectsTheEligibilityToDisableWindowFromConcurrentEnrollment()
    {
        var gate = new PauseDisable();
        await using var fixture = new NotificationFixture { CommandInterceptor = gate };
        await fixture.InitializeAsync();
        var first = await fixture.SessionAsync(fixture.DispatcherId, "Dispatcher");
        var second = await fixture.SessionAsync(fixture.DispatcherId, "Dispatcher");
        var subscription = await fixture.SubscriptionAsync(first, "concurrent-binding");
        await using var revoker = fixture.Services.CreateAsyncScope();
        var sessions = revoker.ServiceProvider.GetRequiredService<HumanSessions>();
        var session = await sessions.FindEligibleAsync(first, CancellationToken.None);
        Assert.NotNull(session);
        await sessions.RevokeAsync(first, CancellationToken.None);
        gate.Armed = true;
        var revoke = revoker.ServiceProvider.GetRequiredService<PushSubscriptions>().RevokeAsync(session, null, CancellationToken.None);
        try
        {
            await gate.Reached.Task.WaitAsync(TimeSpan.FromSeconds(10));
            await using var concurrent = fixture.Services.CreateAsyncScope();
            var other = await concurrent.ServiceProvider.GetRequiredService<HumanSessions>().FindEligibleAsync(second, CancellationToken.None);
            Assert.NotNull(other);
            using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(2));
            var interrupted = await Record.ExceptionAsync(() => concurrent.ServiceProvider.GetRequiredService<PushSubscriptions>()
                .EnrollAsync(other, PushTestData.Enrollment("concurrent-binding"), deadline.Token));
            Assert.True(deadline.IsCancellationRequested);
            // SqlClient cancellation during SaveChanges can surface inside DbUpdateException;
            // either shape must still mean the enrollment could not finish inside the window.
            Assert.True(interrupted is OperationCanceledException or DbUpdateException { InnerException: SqlException });
        }
        finally
        {
            gate.Continue.TrySetResult();
            await revoke.WaitAsync(TimeSpan.FromSeconds(30));
        }
        await using var resumed = fixture.Services.CreateAsyncScope();
        var eligible = await resumed.ServiceProvider.GetRequiredService<HumanSessions>().FindEligibleAsync(second, CancellationToken.None);
        Assert.NotNull(eligible);
        var enrolled = await resumed.ServiceProvider.GetRequiredService<PushSubscriptions>()
            .EnrollAsync(eligible, PushTestData.Enrollment("concurrent-binding"), CancellationToken.None);
        Assert.Equal(EnrollmentOutcome.Enrolled, enrolled.Outcome);
        Assert.Equal(subscription.Id, enrolled.Subscription!.Id);
        await using var database = fixture.Database.CreateContext();
        Assert.True((await database.PushSubscriptions.SingleAsync(value => value.Id == subscription.Id, CancellationToken.None)).IsEnabled);
        Assert.True(await resumed.ServiceProvider.GetRequiredService<PushSubscriptions>().EligibleAsync(subscription.Id, fixture.DispatcherId, CancellationToken.None));
    }

    private sealed class PauseDisable : DbCommandInterceptor
    {
        private int paused;
        public bool Armed { get; set; }
        public TaskCompletionSource Reached { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Continue { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command, CommandEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (Armed && command.CommandText.Contains("UPDATE [", StringComparison.Ordinal)
                && command.CommandText.Contains("[PushSubscriptions]", StringComparison.Ordinal)
                && Interlocked.CompareExchange(ref paused, 1, 0) == 0)
            {
                Reached.TrySetResult();
                await Continue.Task.WaitAsync(cancellationToken);
            }
            return result;
        }
    }
}
