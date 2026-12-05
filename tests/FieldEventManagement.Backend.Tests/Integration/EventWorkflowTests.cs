using FieldEventManagement.Backend.Domain.Events;
using FieldEventManagement.Backend.Features.Workflow;
using FieldEventManagement.Backend.Persistence;
using FieldEventManagement.Backend.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace FieldEventManagement.Backend.Tests.Integration;

[Trait("Category", "Integration")]
[Trait("TestType", "Integration")]
public sealed class EventWorkflowTests(WorkflowFixture fixture) : IClassFixture<WorkflowFixture>
{
    [Theory]
    [InlineData("duplicate", CommandDisposition.Conflict)]
    [InlineData("wrong-requester", CommandDisposition.NotFound)]
    [InlineData("request-version", CommandDisposition.Conflict)]
    [InlineData("decided", CommandDisposition.Conflict)]
    [InlineData("assigned", CommandDisposition.Conflict)]
    public async Task RejectedRequestCommandsPreserveHistoryReceiptsAndRequestState(string fault, CommandDisposition expected)
    {
        var id = await fixture.CreateEventAsync();
        var created = await CompleteAsync(id, fixture.Technician, await fixture.CommandAsync(id, new(EventCommandKind.CreateRequest)));
        if (fault == "decided")
            await CompleteAsync(id, fixture.Technician, await fixture.CommandAsync(id, new(EventCommandKind.WithdrawRequest, Request: created.ResultId)));
        if (fault == "assigned")
            await CompleteAsync(id, fixture.Dispatcher, await fixture.CommandAsync(id, new(EventCommandKind.Assign, Technician: fixture.Technician.UserId)));
        var command = await fixture.CommandAsync(id, fault is "duplicate" or "assigned"
            ? new(EventCommandKind.CreateRequest)
            : new(fault == "wrong-requester" ? EventCommandKind.WithdrawRequest : EventCommandKind.RejectRequest, Request: created.ResultId));
        if (fault == "request-version") command = command with { RequestVersion = Convert.ToBase64String(new byte[8]) };
        var actor = fault == "wrong-requester" ? fixture.SecondTechnician
            : fault is "decided" or "request-version" ? fixture.Dispatcher : fixture.Technician;
        await using var database = fixture.Database.CreateContext();
        var history = await database.EventHistory.CountAsync(value => value.EventId == id, CancellationToken.None);
        var requests = await database.AssignmentRequests.AsNoTracking().Where(value => value.EventId == id)
            .Select(value => new { value.Id, value.Status, value.DecidedAtUtc, value.DecidedByUserId }).ToArrayAsync(CancellationToken.None);
        Assert.Equal(expected, (await fixture.ExecuteAsync(new(id, actor, command))).Disposition);
        Assert.Equal(history, await database.EventHistory.CountAsync(value => value.EventId == id, CancellationToken.None));
        Assert.Equal(requests, await database.AssignmentRequests.AsNoTracking().Where(value => value.EventId == id)
            .Select(value => new { value.Id, value.Status, value.DecidedAtUtc, value.DecidedByUserId }).ToArrayAsync(CancellationToken.None));
        Assert.False(await database.CommandReceipts.AnyAsync(value => value.OperationId == command.OperationId, CancellationToken.None));
        Assert.False(await database.OutboxMessages.AnyAsync(value => value.OperationId == command.OperationId, CancellationToken.None));
    }

    [Fact]
    public async Task RealAssignmentWorkWaitCommentReassignmentAndClosureAreAtomicAndOldOwnerCannotReplay()
    {
        var id = await fixture.CreateEventAsync();
        await CompleteAsync(id, fixture.Dispatcher, await fixture.CommandAsync(id, new(EventCommandKind.Assign, Technician: fixture.Technician.UserId)));
        await CompleteAsync(id, fixture.Technician, await fixture.CommandAsync(id, new(EventCommandKind.Transition, Trigger: EventTrigger.Start)));
        await CompleteAsync(id, fixture.Technician, await fixture.CommandAsync(id, new(EventCommandKind.Transition, Trigger: EventTrigger.Wait)));
        await CompleteAsync(id, fixture.Technician, await fixture.CommandAsync(id, new(EventCommandKind.Transition, Trigger: EventTrigger.Resume)));
        var comment = await fixture.CommandAsync(id, new(EventCommandKind.AddComment, Text: "Immutable technician comment"));
        await CompleteAsync(id, fixture.Technician, comment);
        await CompleteAsync(id, fixture.Dispatcher, await fixture.CommandAsync(id, new(EventCommandKind.Reassign, Technician: fixture.SecondTechnician.UserId)));
        Assert.Equal(CommandDisposition.NotFound, (await fixture.ExecuteAsync(new(id, fixture.Technician, comment))).Disposition);
        await CompleteAsync(id, fixture.SecondTechnician, await fixture.CommandAsync(id, new(EventCommandKind.Transition, Trigger: EventTrigger.Wait)));
        await CompleteAsync(id, fixture.SecondTechnician, await fixture.CommandAsync(id, new(EventCommandKind.Transition, Trigger: EventTrigger.Resume)));
        await CompleteAsync(id, fixture.Dispatcher, await fixture.CommandAsync(id, new(EventCommandKind.Transition, Trigger: EventTrigger.Close)));
        await using var database = fixture.Database.CreateContext();
        var value = await database.Events.AsNoTracking().SingleAsync(value => value.Id == id, CancellationToken.None);
        Assert.Equal(EventStatus.Closed, value.Status);
        Assert.Equal(fixture.SecondTechnician.UserId, value.AssignedTechnicianId);
        var history = await database.EventHistory.Where(value => value.EventId == id).ToListAsync(CancellationToken.None);
        Assert.Equal(10, history.Count);
        Assert.Contains(history, entry => entry.Action == EventAction.Reassign && entry.OldTechnicianId == fixture.Technician.UserId && entry.NewTechnicianId == fixture.SecondTechnician.UserId);
        Assert.Single(await database.EventComments.Where(value => value.EventId == id).ToListAsync(CancellationToken.None));
        var notifications = await database.UserNotifications.Where(value => value.EventId == id).ToArrayAsync(CancellationToken.None);
        Assert.NotEmpty(notifications);
        Assert.All(notifications, notice => Assert.Equal("A field event was updated.", notice.Message));
        Assert.Contains(await database.UserNotifications.Where(value => value.Kind == NotificationKind.EventRemoved).ToListAsync(CancellationToken.None), value =>
            value.UserId == fixture.Technician.UserId && value.EventId == null);
    }

    [Fact]
    public async Task ConcurrentIdenticalOperationReturnsOneReceiptAndChangedInputConflicts()
    {
        var id = await fixture.CreateEventAsync();
        var command = await fixture.CommandAsync(id, new(EventCommandKind.Assign, Technician: fixture.Technician.UserId));
        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => fixture.ExecuteAsync(new(id, fixture.Dispatcher, command))));
        // A loser can still lose the version fence to a winner committing at that instant. The
        // contract answers such a conflict by asking the client to refresh, and reissuing the
        // identical operation must replay the recorded receipt; every invariant below still applies.
        for (var index = 0; index < results.Length; index++)
            if (results[index].Disposition != CommandDisposition.Completed)
                results[index] = await fixture.ExecuteAsync(new(id, fixture.Dispatcher, command));
        Assert.All(results, result => Assert.Equal(CommandDisposition.Completed, result.Disposition));
        Assert.All(results, result => Assert.Equal(results[0].Response, result.Response));
        Assert.Equal(CommandDisposition.Conflict, (await fixture.ExecuteAsync(new(id, fixture.Dispatcher, command with { TechnicianId = fixture.SecondTechnician.UserId }))).Disposition);
        await using var database = fixture.Database.CreateContext();
        Assert.Single(await database.CommandReceipts.Where(value => value.OperationId == command.OperationId).ToListAsync(CancellationToken.None));
        Assert.Equal(2, await database.EventHistory.CountAsync(value => value.EventId == id, CancellationToken.None));
        Assert.Single(await database.UserNotifications.Where(value => value.OperationId == command.OperationId).ToListAsync(CancellationToken.None));
    }

    [Fact]
    public async Task LostCommitResponseReplaysOriginalResultBeforeStaleVersionValidation()
    {
        var id = await fixture.CreateEventAsync();
        var command = await fixture.CommandAsync(id, new(EventCommandKind.ChangePriority, Priority: EventPriority.Critical));
        await using var provider = fixture.Provider(new LoseCommitResponse());
        await using var scope = provider.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<EventCommandService>();
        await Assert.ThrowsAsync<IOException>(() => service.ExecuteAsync(new(id, fixture.Dispatcher, command), CancellationToken.None));
        var replay = await fixture.ExecuteAsync(new(id, fixture.Dispatcher, command));
        Assert.Equal(CommandDisposition.Completed, replay.Disposition);
        await using var database = fixture.Database.CreateContext();
        Assert.Equal(2, await database.EventHistory.CountAsync(value => value.EventId == id, CancellationToken.None));
        Assert.Single(await database.CommandReceipts.Where(value => value.OperationId == command.OperationId).ToListAsync(CancellationToken.None));
        Assert.True(await database.OutboxMessages.AnyAsync(value => value.OperationId == command.OperationId && value.WorkKind == OutboxWorkKind.LiveInvalidation, CancellationToken.None));
        Assert.False(await database.UserNotifications.AnyAsync(value => value.OperationId == command.OperationId, CancellationToken.None));
    }

    [Fact]
    public async Task ProviderRetriesAnUncertainCommitWithAFreshContextAndOriginalIdentifiers()
    {
        var id = await fixture.CreateEventAsync();
        var command = await fixture.CommandAsync(id, new(EventCommandKind.Assign, Technician: fixture.Technician.UserId));
        await using var provider = fixture.Provider(new LoseCommitResponse(transient: true));
        await using var scope = provider.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<EventCommandService>()
            .ExecuteAsync(new(id, fixture.Dispatcher, command), CancellationToken.None);
        Assert.Equal(CommandDisposition.Completed, result.Disposition);
        await using var database = fixture.Database.CreateContext();
        Assert.Equal(2, await database.EventHistory.CountAsync(value => value.EventId == id, CancellationToken.None));
        Assert.Single(await database.UserNotifications.Where(value => value.OperationId == command.OperationId).ToListAsync(CancellationToken.None));
        Assert.Single(await database.CommandReceipts.Where(value => value.OperationId == command.OperationId).ToListAsync(CancellationToken.None));
    }

    [Fact]
    public async Task ApprovalRaceHasOneWinnerAndResolvesEveryOtherPendingRequest()
    {
        var id = await fixture.CreateEventAsync();
        var first = await CompleteAsync(id, fixture.Technician, await fixture.CommandAsync(id, new(EventCommandKind.CreateRequest)));
        var second = await CompleteAsync(id, fixture.SecondTechnician, await fixture.CommandAsync(id, new(EventCommandKind.CreateRequest)));
        var a = await fixture.CommandAsync(id, new(EventCommandKind.ApproveRequest, Request: first.ResultId));
        var b = await fixture.CommandAsync(id, new(EventCommandKind.ApproveRequest, Request: second.ResultId));
        var results = await Task.WhenAll(fixture.ExecuteAsync(new(id, fixture.Dispatcher, a)), fixture.ExecuteAsync(new(id, fixture.Dispatcher, b)));
        Assert.Single(results, value => value.Disposition == CommandDisposition.Completed);
        Assert.Single(results, value => value.Disposition == CommandDisposition.Conflict);
        await using var database = fixture.Database.CreateContext();
        var requests = await database.AssignmentRequests.Where(value => value.EventId == id).ToArrayAsync(CancellationToken.None);
        Assert.Single(requests, value => value.Status == AssignmentRequestStatus.Approved);
        Assert.Single(requests, value => value.Status == AssignmentRequestStatus.Rejected);
        Assert.Equal(EventStatus.Assigned, (await database.Events.SingleAsync(value => value.Id == id, CancellationToken.None)).Status);
    }

    [Fact]
    public async Task RequestWithdrawalRejectionDirectAssignmentCancellationAndStaleVersionsAreEnforced()
    {
        var id = await fixture.CreateEventAsync();
        var requested = await CompleteAsync(id, fixture.Technician, await fixture.CommandAsync(id, new(EventCommandKind.CreateRequest)));
        await CompleteAsync(id, fixture.Technician, await fixture.CommandAsync(id, new(EventCommandKind.WithdrawRequest, Request: requested.ResultId)));
        requested = await CompleteAsync(id, fixture.Technician, await fixture.CommandAsync(id, new(EventCommandKind.CreateRequest)));
        await CompleteAsync(id, fixture.Dispatcher, await fixture.CommandAsync(id, new(EventCommandKind.RejectRequest, Request: requested.ResultId)));
        requested = await CompleteAsync(id, fixture.Technician, await fixture.CommandAsync(id, new(EventCommandKind.CreateRequest)));
        var stale = await fixture.CommandAsync(id, new(EventCommandKind.ChangePriority, Priority: EventPriority.High));
        await CompleteAsync(id, fixture.Dispatcher, await fixture.CommandAsync(id, new(EventCommandKind.Assign, Technician: fixture.SecondTechnician.UserId)));
        Assert.Equal(CommandDisposition.Conflict, (await fixture.ExecuteAsync(new(id, fixture.Dispatcher, stale))).Disposition);
        await CompleteAsync(id, fixture.Dispatcher, await fixture.CommandAsync(id, new(EventCommandKind.Transition, Trigger: EventTrigger.Cancel)));
        await using var database = fixture.Database.CreateContext();
        Assert.Equal(AssignmentRequestStatus.Rejected, (await database.AssignmentRequests.SingleAsync(value => value.Id == requested.ResultId, CancellationToken.None)).Status);
        Assert.Equal(EventStatus.Cancelled, (await database.Events.SingleAsync(value => value.Id == id, CancellationToken.None)).Status);
    }

    [Fact]
    public async Task FailedCommitRollsBackMutationHistoryReceiptsNotificationsAndOutbox()
    {
        var id = await fixture.CreateEventAsync();
        var command = await fixture.CommandAsync(id, new(EventCommandKind.Assign, Technician: fixture.Technician.UserId));
        await using var provider = fixture.Provider(new RejectCommit());
        await using var scope = provider.CreateAsyncScope();
        await Assert.ThrowsAsync<IOException>(() => scope.ServiceProvider.GetRequiredService<EventCommandService>()
            .ExecuteAsync(new(id, fixture.Dispatcher, command), CancellationToken.None));
        await using var database = fixture.Database.CreateContext();
        Assert.Equal(EventStatus.New, (await database.Events.SingleAsync(value => value.Id == id, CancellationToken.None)).Status);
        Assert.Equal(1, await database.EventHistory.CountAsync(value => value.EventId == id, CancellationToken.None));
        Assert.False(await database.CommandReceipts.AnyAsync(value => value.OperationId == command.OperationId, CancellationToken.None));
        Assert.False(await database.UserNotifications.AnyAsync(value => value.OperationId == command.OperationId, CancellationToken.None));
        Assert.False(await database.OutboxMessages.AnyAsync(value => value.OperationId == command.OperationId, CancellationToken.None));
        await CompleteAsync(id, fixture.Dispatcher, command);
    }

    [Fact]
    public async Task DirectAssignmentAndRequestApprovalRaceCannotBothWin()
    {
        var id = await fixture.CreateEventAsync();
        var request = await CompleteAsync(id, fixture.Technician, await fixture.CommandAsync(id, new(EventCommandKind.CreateRequest)));
        var approve = await fixture.CommandAsync(id, new(EventCommandKind.ApproveRequest, Request: request.ResultId));
        var assign = await fixture.CommandAsync(id, new(EventCommandKind.Assign, Technician: fixture.SecondTechnician.UserId));
        var results = await Task.WhenAll(fixture.ExecuteAsync(new(id, fixture.Dispatcher, approve)), fixture.ExecuteAsync(new(id, fixture.Dispatcher, assign)));
        Assert.Single(results, value => value.Disposition == CommandDisposition.Completed);
        Assert.Single(results, value => value.Disposition == CommandDisposition.Conflict);
        await using var database = fixture.Database.CreateContext();
        Assert.False(await database.AssignmentRequests.AnyAsync(value => value.EventId == id && value.Status == AssignmentRequestStatus.Pending, CancellationToken.None));
        Assert.Equal(EventStatus.Assigned, (await database.Events.SingleAsync(value => value.Id == id, CancellationToken.None)).Status);
    }

    private sealed class RejectCommit : DbTransactionInterceptor
    {
        public override ValueTask<InterceptionResult> TransactionCommittingAsync(System.Data.Common.DbTransaction transaction,
            TransactionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default) =>
            ValueTask.FromException<InterceptionResult>(new IOException("Injected failure before commit"));
    }

    [Fact]
    public async Task DifferentActorsCanUseTheSameOperationIdWithoutSharingNotificationDeduplication()
    {
        var firstId = await fixture.CreateEventAsync(); var secondId = await fixture.CreateEventAsync();
        await CompleteAsync(firstId, fixture.Dispatcher, await fixture.CommandAsync(firstId, new(EventCommandKind.Assign, Technician: fixture.Technician.UserId)));
        await CompleteAsync(secondId, fixture.Dispatcher, await fixture.CommandAsync(secondId, new(EventCommandKind.Assign, Technician: fixture.SecondTechnician.UserId)));
        var operationId = Guid.NewGuid();
        var first = (await fixture.CommandAsync(firstId, new(EventCommandKind.AddComment, Text: "First actor comment"))) with { OperationId = operationId };
        var second = (await fixture.CommandAsync(secondId, new(EventCommandKind.AddComment, Text: "Second actor comment"))) with { OperationId = operationId };
        await CompleteAsync(firstId, fixture.Technician, first);
        await CompleteAsync(secondId, fixture.SecondTechnician, second);
        await using var database = fixture.Database.CreateContext();
        Assert.Equal(2, await database.CommandReceipts.CountAsync(value => value.OperationId == operationId, CancellationToken.None));
        Assert.Equal(2, await database.UserNotifications.CountAsync(value => value.OperationId == operationId && value.UserId == fixture.Dispatcher.UserId, CancellationToken.None));
    }

    private async Task<CommandResponse> CompleteAsync(Guid id, EventActor actor, EventCommand command)
    {
        var result = await fixture.ExecuteAsync(new(id, actor, command));
        Assert.Equal(CommandDisposition.Completed, result.Disposition);
        return result.Response!;
    }
    private sealed class LoseCommitResponse(bool transient = false) : DbTransactionInterceptor
    {
        private bool lost;
        public override Task TransactionCommittedAsync(System.Data.Common.DbTransaction transaction, TransactionEndEventData eventData,
            CancellationToken cancellationToken = default)
        {
            if (!lost) { lost = true; throw transient ? new TimeoutException("Injected uncertain provider commit") : new IOException("Injected lost commit response"); }
            return Task.CompletedTask;
        }
    }
}
