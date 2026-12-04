using FieldEventManagement.Backend.Domain.Events;

namespace FieldEventManagement.Backend.Tests;

[Trait("TestType", "Unit")]
public sealed class RequestAuditBoundaryTests
{
    private static readonly EventActor Dispatcher = new("dispatcher", ActorRole.Dispatcher, true);
    private static readonly EventActor Technician = new("technician", ActorRole.Technician, true);
    private static readonly TimeProvider Clock = new AuditClock();

    [Theory]
    [InlineData(EventAction.RequestCreated, ActorRole.Technician)]
    [InlineData(EventAction.RequestWithdrawn, ActorRole.Technician)]
    [InlineData(EventAction.RequestApproved, ActorRole.Dispatcher)]
    [InlineData(EventAction.RequestRejected, ActorRole.Dispatcher)]
    public void ValidRequestActionAddsOneHumanAuditWithoutChangingLifecycle(EventAction action, ActorRole role)
    {
        var value = Create();
        if (action == EventAction.RequestApproved) value.Assign(new(Dispatcher, Clock), Technician.UserId, true);
        var actor = role == ActorRole.Dispatcher ? Dispatcher : Technician;
        var previousCount = value.History.Count;
        var previousRevision = value.Revision;
        var previousStatus = value.Status;
        var previousAssignee = value.AssignedTechnicianId;
        var historyId = Guid.Parse("019b0000-0000-7000-8000-000000000009");
        value.RecordRequest(new(actor, Clock, historyId), action);
        Assert.Equal(previousCount + 1, value.History.Count);
        Assert.Equal(previousRevision + 1, value.Revision);
        Assert.Equal(previousStatus, value.Status);
        Assert.Equal(previousAssignee, value.AssignedTechnicianId);
        var entry = value.History.Last();
        Assert.Equal(historyId, entry.Id);
        Assert.Equal(value.Id, entry.EventId);
        Assert.Equal(action, entry.Action);
        Assert.Equal(AuditActorType.Human, entry.ActorType);
        Assert.Equal(actor.UserId, entry.ActorId);
        Assert.Equal(previousStatus, entry.OldStatus);
        Assert.Equal(previousStatus, entry.NewStatus);
        Assert.Equal(Clock.GetUtcNow(), entry.CreatedAtUtc);
    }

    [Theory]
    [InlineData(EventAction.RequestCreated, ActorRole.Dispatcher, true)]
    [InlineData(EventAction.RequestWithdrawn, ActorRole.Dispatcher, true)]
    [InlineData(EventAction.RequestApproved, ActorRole.Technician, true)]
    [InlineData(EventAction.RequestRejected, ActorRole.Technician, true)]
    [InlineData(EventAction.RequestCreated, ActorRole.Technician, false)]
    [InlineData(EventAction.RequestApproved, ActorRole.Dispatcher, false)]
    [InlineData((EventAction)999, ActorRole.Dispatcher, true)]
    public void InvalidActorOrActionCannotAppendHistoryOrAdvanceRevision(EventAction action, ActorRole role, bool enabled)
    {
        var value = Create();
        var before = value.Revision;
        var actor = new EventActor("actor", role, enabled);
        Assert.Throws<UnauthorizedAccessException>(() => value.RecordRequest(new(actor, Clock), action));
        Assert.Single(value.History);
        Assert.Equal(before, value.Revision);
        Assert.Equal(EventStatus.New, value.Status);
    }

    [Theory]
    [InlineData(EventAction.RequestApproved, false)]
    [InlineData(EventAction.RequestCreated, true)]
    [InlineData(EventAction.RequestWithdrawn, true)]
    [InlineData(EventAction.RequestRejected, true)]
    public void RequestAuditRejectsTheWrongEventStateWithoutPartialMutation(EventAction action, bool assigned)
    {
        var value = Create();
        if (assigned) value.Assign(new(Dispatcher, Clock), Technician.UserId, true);
        var before = value.Revision;
        var history = value.History.ToArray();
        var actor = action is EventAction.RequestCreated or EventAction.RequestWithdrawn ? Technician : Dispatcher;
        Assert.Throws<InvalidOperationException>(() => value.RecordRequest(new(actor, Clock), action));
        Assert.Equal(history, value.History);
        Assert.Equal(before, value.Revision);
        Assert.Equal(assigned ? EventStatus.Assigned : EventStatus.New, value.Status);
    }

    private static FieldEvent Create() => FieldEvent.Create(new(Guid.CreateVersion7(), "source", "external", new string('a', 64), "machine"),
        new("alarm", "Request audit", null, null, null, null, EventPriority.Normal, Clock.GetUtcNow()), Clock);
    private sealed class AuditClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 12, 4, 10, 0, 0, TimeSpan.Zero);
    }
}
