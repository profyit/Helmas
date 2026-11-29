using System.Text.RegularExpressions;
using FieldEventManagement.Backend.Domain.Events;
using FieldEventManagement.Backend.Features.Events;

namespace FieldEventManagement.Backend.Tests;

public sealed partial class EventDomainTests
{
    private static readonly EventActor Dispatcher = new("dispatcher", ActorRole.Dispatcher, true);
    private static readonly EventActor Technician = new("technician", ActorRole.Technician, true);
    private static readonly TimeProvider Clock = new FixedClock();

    public static TheoryData<EventStatus, EventTrigger, EventStatus?> TransitionMatrix
    {
        get
        {
            var legal = new Dictionary<(EventStatus, EventTrigger), EventStatus>
            {
                [(EventStatus.New, EventTrigger.Assign)] = EventStatus.Assigned,
                [(EventStatus.New, EventTrigger.Cancel)] = EventStatus.Cancelled,
                [(EventStatus.Assigned, EventTrigger.Start)] = EventStatus.InProgress,
                [(EventStatus.Assigned, EventTrigger.Cancel)] = EventStatus.Cancelled,
                [(EventStatus.InProgress, EventTrigger.Wait)] = EventStatus.Waiting,
                [(EventStatus.InProgress, EventTrigger.Close)] = EventStatus.Closed,
                [(EventStatus.InProgress, EventTrigger.Cancel)] = EventStatus.Cancelled,
                [(EventStatus.Waiting, EventTrigger.Resume)] = EventStatus.InProgress,
                [(EventStatus.Waiting, EventTrigger.Cancel)] = EventStatus.Cancelled
            };
            var data = new TheoryData<EventStatus, EventTrigger, EventStatus?>();
            foreach (var status in Enum.GetValues<EventStatus>())
                foreach (var trigger in Enum.GetValues<EventTrigger>())
                    data.Add(status, trigger, legal.TryGetValue((status, trigger), out var target) ? target : null);
            return data;
        }
    }

    [Theory]
    [MemberData(nameof(TransitionMatrix))]
    public void EveryStateTriggerPairEnforcesDocumentedLifecycle(EventStatus status, EventTrigger trigger, EventStatus? target)
    {
        var value = At(status);
        var count = value.History.Count;
        void Act()
        {
            if (trigger == EventTrigger.Assign) value.Assign(Dispatcher, Technician.UserId, true, Clock);
            else value.Transition(Dispatcher, trigger, Clock);
        }
        Assert.Equal(target.HasValue, value.AllowedTriggers(Dispatcher).Contains(trigger));
        if (target.HasValue)
        {
            Act();
            Assert.Equal(target.Value, value.Status);
            Assert.Equal(count + 1, value.History.Count);
            var entry = value.History.Last();
            Assert.Equal(status, entry.OldStatus);
            Assert.Equal(target, entry.NewStatus);
            Assert.Equal(Dispatcher.UserId, entry.ActorId);
        }
        else
        {
            Assert.Throws<InvalidOperationException>(Act);
            Assert.Equal(status, value.Status);
            Assert.Equal(count, value.History.Count);
        }
    }

    [Theory]
    [InlineData(EventStatus.Assigned, EventTrigger.Start)]
    [InlineData(EventStatus.InProgress, EventTrigger.Wait)]
    [InlineData(EventStatus.Waiting, EventTrigger.Resume)]
    public void OnlyCurrentEnabledTechnicianCanOperateOwnWorkflow(EventStatus status, EventTrigger trigger)
    {
        var value = At(status);
        foreach (var actor in new[] { Technician with { UserId = "other" }, Technician with { IsEnabled = false }, Dispatcher with { IsEnabled = false } })
        {
            Assert.Empty(value.AllowedTriggers(actor));
            Assert.Throws<UnauthorizedAccessException>(() => value.Transition(actor, trigger, Clock));
            Assert.Throws<UnauthorizedAccessException>(() => value.AddComment(actor, "comment", Clock));
        }
        Assert.Throws<UnauthorizedAccessException>(() => value.Transition(Technician, EventTrigger.Cancel, Clock));
        Assert.Throws<UnauthorizedAccessException>(() => value.ChangePriority(Technician, EventPriority.High, Clock));
        value.Transition(Technician, trigger, Clock);
        Assert.Equal(Technician.UserId, value.History.Last().ActorId);
    }

    [Theory]
    [InlineData(EventStatus.Assigned)]
    [InlineData(EventStatus.InProgress)]
    [InlineData(EventStatus.Waiting)]
    public void ReassignmentPreservesStateAndImmediatelyRevokesPreviousOwner(EventStatus status)
    {
        var value = At(status);
        Assert.Throws<UnauthorizedAccessException>(() => value.Reassign(Technician, "replacement", true, Clock));
        Assert.Throws<InvalidOperationException>(() => value.Reassign(Dispatcher, "replacement", false, Clock));
        Assert.Throws<InvalidOperationException>(() => value.Reassign(Dispatcher, Technician.UserId, true, Clock));
        value.Reassign(Dispatcher, "replacement", true, Clock, "handover");
        Assert.Equal(status, value.Status);
        Assert.Empty(value.AllowedTriggers(Technician));
        Assert.Throws<UnauthorizedAccessException>(() => value.AddComment(Technician, "stale owner", Clock));
        Assert.Equal(Technician.UserId, value.History.Last().OldTechnicianId);
        Assert.Equal("replacement", value.History.Last().NewTechnicianId);
        Assert.Equal("handover", value.History.Last().Reason);
    }

    [Theory]
    [InlineData(EventStatus.Closed)]
    [InlineData(EventStatus.Cancelled)]
    public void TerminalEventsAreReadOnly(EventStatus status)
    {
        var value = At(status);
        Assert.Throws<InvalidOperationException>(() => value.Reassign(Dispatcher, "replacement", true, Clock));
        Assert.Throws<InvalidOperationException>(() => value.ChangePriority(Dispatcher, EventPriority.Critical, Clock));
        Assert.Throws<InvalidOperationException>(() => value.AddComment(Dispatcher, "late", Clock));
        Assert.Empty(value.AllowedTriggers(Dispatcher));
    }

    [Fact]
    public void AuditAndCommentsUseUtcAndAdvanceRevisionEvenWhenClockDoesNotMove()
    {
        var value = At(EventStatus.Assigned);
        var revision = value.Revision;
        var updated = value.UpdatedAtUtc;
        value.AddComment(Technician, "  preserved text  ", Clock);
        Assert.Equal(revision + 1, value.Revision);
        Assert.Equal(updated, value.UpdatedAtUtc);
        Assert.Equal(TimeSpan.Zero, value.Comments.Single().CreatedAtUtc.Offset);
        Assert.Equal("  preserved text  ", value.Comments.Single().Text);
        value.ChangePriority(Dispatcher, EventPriority.Critical, Clock);
        Assert.Equal(EventPriority.Normal, value.History.Last().OldPriority);
        Assert.Equal(EventPriority.Critical, value.History.Last().NewPriority);
        Assert.Equal(AuditActorType.Machine, value.History.First().ActorType);
        Assert.Equal(TimeSpan.Zero, value.OccurredAtUtc.Offset);
    }

    [Theory]
    [InlineData("", "id")]
    [InlineData(" source", "id")]
    [InlineData("source", "id ")]
    public void RejectAmbiguousIdentifiers(string source, string external) =>
        Assert.Throws<ArgumentException>(() => Create(source, external));

    [Fact]
    public void RejectCoordinatesAndSubMillisecondOccurrenceTime()
    {
        var origin = new EventOrigin(Guid.NewGuid(), "source", "id", new string('a', 64), "agent");
        var details = new EventDetails("type", "title", null, null, null, null, EventPriority.Normal, Clock.GetUtcNow());
        foreach (var invalid in new[] { details with { Latitude = 1 }, details with { Latitude = 91, Longitude = 1 },
            details with { Latitude = 1.0000001m, Longitude = 1 }, details with { OccurredAtUtc = details.OccurredAtUtc.AddTicks(1) },
            details with { Priority = (EventPriority)99 } })
            Assert.ThrowsAny<ArgumentException>(() => FieldEvent.Create(origin, invalid, Clock));
    }

    [Fact]
    public void StatusFilterMirrorsPersistedStatusValuesAndKeepsActiveSeparate() =>
        Assert.Equal(Enum.GetValues<EventStatus>().Select(value => (int)value),
            Enum.GetValues<EventStatusFilter>().Where(value => value != EventStatusFilter.Active).Select(value => (int)value));

    [Fact]
    public void QueryFiltersAcceptDefinedValuesAndRejectNumbersOutsideTheEnums()
    {
        Assert.True(EventQueries.Valid(new EventQuery(Status: EventStatusFilter.Active, Priority: EventPriority.Critical, Sort: EventSort.Priority)));
        Assert.False(EventQueries.Valid(new EventQuery(Status: (EventStatusFilter)0)));
        Assert.False(EventQueries.Valid(new EventQuery(Status: (EventStatusFilter)99)));
        Assert.False(EventQueries.Valid(new EventQuery(Priority: (EventPriority)99)));
        Assert.False(EventQueries.Valid(new EventQuery(Sort: (EventSort)99)));
        Assert.False(EventQueries.Valid(new EventQuery(Take: EventQueries.MaximumPageSize + 1)));
    }

    [Fact]
    public void GeneratedGraphMatchesArchitectureTransitions()
    {
        var documented = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ARCHITECTURE.md"));
        static string[] Edges(string graph) => TransitionEdge().Matches(graph).Select(match =>
            $"{match.Groups[1].Value}|{match.Groups[2].Value}|{match.Groups[3].Value}").Order(StringComparer.Ordinal).ToArray();
        Assert.Equal(9, Edges(EventStateMachine.Mermaid()).Length);
        Assert.Equal(Edges(documented), Edges(EventStateMachine.Mermaid()));
    }

    [GeneratedRegex(@"\b(New|Assigned|InProgress|Waiting|Closed|Cancelled)\s*-->\s*(New|Assigned|InProgress|Waiting|Closed|Cancelled)\s*:\s*(Assign|Start|Wait|Resume|Close|Cancel)\b")]
    private static partial Regex TransitionEdge();

    private static FieldEvent Create(string source = "source", string external = "id") => FieldEvent.Create(
        new EventOrigin(Guid.NewGuid(), source, external, new string('a', 64), "agent"),
        new EventDetails("type", "title", null, null, null, null, EventPriority.Normal, Clock.GetUtcNow()), Clock);

    private static FieldEvent At(EventStatus status)
    {
        var value = Create();
        if (status == EventStatus.New) return value;
        if (status == EventStatus.Cancelled) { value.Transition(Dispatcher, EventTrigger.Cancel, Clock); return value; }
        value.Assign(Dispatcher, Technician.UserId, true, Clock);
        if (status == EventStatus.Assigned) return value;
        value.Transition(Technician, EventTrigger.Start, Clock);
        if (status == EventStatus.Waiting) value.Transition(Technician, EventTrigger.Wait, Clock);
        if (status == EventStatus.Closed) value.Transition(Dispatcher, EventTrigger.Close, Clock);
        return value;
    }

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 11, 27, 14, 0, 0, TimeSpan.FromHours(2));
    }
}
