using System.Text.RegularExpressions;
using FieldEventManagement.Backend.Domain.Events;
using FieldEventManagement.Backend.Features.Events;
using FieldEventManagement.Backend.Persistence;
using Microsoft.EntityFrameworkCore;
using IngestionLimits = FieldEventManagement.Contracts.IngestionLimits;

namespace FieldEventManagement.Backend.Tests;

[Trait("TestType", "Unit")]
public sealed partial class EventDomainTests
{
    private static readonly EventActor Dispatcher = new("dispatcher", ActorRole.Dispatcher, true);
    private static readonly EventActor Technician = new("technician", ActorRole.Technician, true);
    private static readonly TimeProvider Clock = new FixedClock();

    [Fact]
    public void RejectedAndUnchangedMutationsLeaveDomainStateAndAuditUntouched()
    {
        var value = Create();
        var revision = value.Revision;
        var history = value.History.Count;
        value.ChangePriority(new(Dispatcher, Clock), value.Priority);
        Assert.Throws<ArgumentOutOfRangeException>(() => value.ChangePriority(new(Dispatcher, Clock), (EventPriority)99));
        Assert.Throws<InvalidOperationException>(() => value.Transition(new(Dispatcher, Clock), EventTrigger.Assign));
        Assert.Throws<ArgumentException>(() => value.Transition(new(Dispatcher, Clock), EventTrigger.Cancel, new string('x', EventLimits.Reason + 1)));
        Assert.Throws<UnauthorizedAccessException>(() => value.ChangePriority(new(Dispatcher with { UserId = "" }, Clock), EventPriority.High));
        Assert.Throws<UnauthorizedAccessException>(() => value.AddComment(new(Technician, Clock), "Unassigned technician"));
        Assert.Equal(EventStatus.New, value.Status);
        Assert.Equal(EventPriority.Normal, value.Priority);
        Assert.Equal(revision, value.Revision);
        Assert.Equal(history, value.History.Count);
        Assert.Empty(value.Comments);
    }

    [Fact]
    public void CreationRequiresAMessageIdentity()
    {
        var error = Assert.Throws<ArgumentException>(() => FieldEvent.Create(
            new EventOrigin(Guid.Empty, "source", "external", new string('a', 64), "agent"),
            new EventDetails("alarm", "Event", null, null, null, null, EventPriority.Normal, Clock.GetUtcNow()), Clock));
        Assert.Equal("origin", error.ParamName);
    }

    [Theory]
    [InlineData("type")]
    [InlineData("search")]
    [InlineData("technician")]
    public void EveryTextFilterEnforcesItsOwnedMaximum(string field)
    {
        var query = field switch
        {
            "type" => new EventQuery(Type: new string('x', IngestionLimits.Type + 1)),
            "search" => new EventQuery(Search: new string('x', IngestionLimits.Title + 1)),
            _ => new EventQuery(TechnicianId: new string('x', EventLimits.UserId + 1))
        };
        Assert.False(EventQueries.Valid(query));
    }

    [Fact]
    public void SearchAndTechnicianFiltersSelectOnlyMatchingEvents()
    {
        var assigned = Create();
        assigned.Assign(new(Dispatcher, Clock), Technician.UserId, true);
        var values = new[] { Create(), assigned }.AsQueryable();
        var filter = new EventQuery(Search: "title", TechnicianId: Technician.UserId);
        Assert.Equal(assigned.Id, Assert.Single(EventQueries.Filter(values, filter)).Id);
        Assert.Empty(EventQueries.Filter(values, filter with { Search = "absent" }));
        Assert.Empty(EventQueries.Filter(values, filter with { TechnicianId = "unrelated" }));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-fingerprint")]
    [InlineData("gggggggggggggggggggggggggggggggggggggggggggggggggggggggggggggggg")]
    public void CreationRejectsMissingShortAndNonHexFingerprints(string? fingerprint)
    {
        var origin = new EventOrigin(Guid.NewGuid(), "source", "event", fingerprint!, "agent");
        var details = new EventDetails("type", "title", null, null, null, null, EventPriority.Normal, Clock.GetUtcNow());
        var error = Assert.Throws<ArgumentException>(() => FieldEvent.Create(origin, details, Clock));
        Assert.Equal("origin", error.ParamName);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(99)]
    public void UnknownTriggerCannotBecomeAnAllowedAction(int trigger)
    {
        var error = Assert.Throws<ArgumentOutOfRangeException>(() => FieldEvent.Action((EventTrigger)trigger));
        Assert.Equal("trigger", error.ParamName);
    }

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
            if (trigger == EventTrigger.Assign) value.Assign(new(Dispatcher, Clock), Technician.UserId, true);
            else value.Transition(new(Dispatcher, Clock), trigger);
        }
        Assert.Equal(target.HasValue, FieldEvent.AllowedActions(value.Status, value.AssignedTechnicianId, Dispatcher).Contains(FieldEvent.Action(trigger)));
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
            Assert.Empty(FieldEvent.AllowedActions(value.Status, value.AssignedTechnicianId, actor));
            Assert.Throws<UnauthorizedAccessException>(() => value.Transition(new(actor, Clock), trigger));
            Assert.Throws<UnauthorizedAccessException>(() => value.AddComment(new(actor, Clock), "comment"));
        }
        Assert.Throws<UnauthorizedAccessException>(() => value.Transition(new(Technician, Clock), EventTrigger.Cancel));
        Assert.Throws<UnauthorizedAccessException>(() => value.ChangePriority(new(Technician, Clock), EventPriority.High));
        value.Transition(new(Technician, Clock), trigger);
        Assert.Equal(Technician.UserId, value.History.Last().ActorId);
    }

    [Theory]
    [InlineData(EventStatus.Assigned)]
    [InlineData(EventStatus.InProgress)]
    [InlineData(EventStatus.Waiting)]
    public void ReassignmentPreservesStateAndImmediatelyRevokesPreviousOwner(EventStatus status)
    {
        var value = At(status);
        Assert.Throws<UnauthorizedAccessException>(() => value.Reassign(new(Technician, Clock), "replacement", true));
        Assert.Throws<InvalidOperationException>(() => value.Reassign(new(Dispatcher, Clock), "replacement", false));
        Assert.Throws<InvalidOperationException>(() => value.Reassign(new(Dispatcher, Clock), Technician.UserId, true));
        value.Reassign(new(Dispatcher, Clock), "replacement", true, "handover");
        Assert.Equal(status, value.Status);
        Assert.Empty(FieldEvent.AllowedActions(value.Status, value.AssignedTechnicianId, Technician));
        Assert.Throws<UnauthorizedAccessException>(() => value.AddComment(new(Technician, Clock), "stale owner"));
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
        Assert.Throws<InvalidOperationException>(() => value.Reassign(new(Dispatcher, Clock), "replacement", true));
        Assert.Throws<InvalidOperationException>(() => value.ChangePriority(new(Dispatcher, Clock), EventPriority.Critical));
        Assert.Throws<InvalidOperationException>(() => value.AddComment(new(Dispatcher, Clock), "late"));
        Assert.Empty(FieldEvent.AllowedActions(value.Status, value.AssignedTechnicianId, Dispatcher));
    }

    [Fact]
    public void AuditAndCommentsUseUtcAndAdvanceRevisionEvenWhenClockDoesNotMove()
    {
        var value = At(EventStatus.Assigned);
        var revision = value.Revision;
        var updated = value.UpdatedAtUtc;
        value.AddComment(new(Technician, Clock), "  preserved text  ");
        Assert.Equal(revision + 1, value.Revision);
        Assert.Equal(updated, value.UpdatedAtUtc);
        Assert.Equal(TimeSpan.Zero, value.Comments.Single().CreatedAtUtc.Offset);
        Assert.Equal("  preserved text  ", value.Comments.Single().Text);
        value.ChangePriority(new(Dispatcher, Clock), EventPriority.Critical);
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

    [Theory]
    [InlineData(null, 6)]
    [InlineData(EventStatusFilter.Active, 4)]
    [InlineData(EventStatusFilter.New, 1)]
    [InlineData(EventStatusFilter.Assigned, 1)]
    [InlineData(EventStatusFilter.InProgress, 1)]
    [InlineData(EventStatusFilter.Waiting, 1)]
    [InlineData(EventStatusFilter.Closed, 1)]
    [InlineData(EventStatusFilter.Cancelled, 1)]
    public void StatusFilteringPreservesConcreteAndActiveViews(EventStatusFilter? status, int count)
    {
        var events = Enum.GetValues<EventStatus>().Select(At).AsQueryable();
        var result = EventQueries.Filter(events, new EventQuery(Status: status)).ToArray();
        Assert.Equal(count, result.Length);
        if (status == EventStatusFilter.Active)
            Assert.All(result, value => Assert.Contains(value.Status, new[] { EventStatus.New, EventStatus.Assigned, EventStatus.InProgress, EventStatus.Waiting }));
        else if (status is { } selected)
            Assert.Equal((EventStatus)selected, Assert.Single(result).Status);
    }

    [Theory]
    [InlineData(null, "ReceivedAtUtc")]
    [InlineData(EventSort.ReceivedAtUtc, "ReceivedAtUtc")]
    [InlineData(EventSort.Priority, "Priority")]
    [InlineData(EventSort.Title, "Title")]
    [InlineData(EventSort.Status, "Status")]
    [InlineData(EventSort.UpdatedAtUtc, "UpdatedAtUtc")]
    public void SortsRetainDeterministicTiesAndSqlTranslation(EventSort? sort, string column)
    {
        var events = new[] { Create(external: "first"), Create(external: "second") };
        using var database = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer("Server=unused;Database=QueryTranslation;Integrated Security=True;Encrypt=True").UseOpenIddict().Options);
        foreach (var descending in new[] { false, true })
        {
            var filter = new EventQuery(Sort: sort, Descending: descending);
            var expected = descending ? events.Select(value => value.Id).OrderDescending() : events.Select(value => value.Id).Order();
            Assert.Equal(expected, EventQueries.Order(events.AsQueryable(), filter).Select(value => value.Id));
            var sql = EventQueries.Order(database.Events, filter).ToQueryString();
            Assert.Contains(descending ? $"ORDER BY [e].[{column}] DESC, [e].[Id] DESC" : $"ORDER BY [e].[{column}], [e].[Id]", sql, StringComparison.Ordinal);
        }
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
        if (status == EventStatus.Cancelled) { value.Transition(new(Dispatcher, Clock), EventTrigger.Cancel); return value; }
        value.Assign(new(Dispatcher, Clock), Technician.UserId, true);
        if (status == EventStatus.Assigned) return value;
        value.Transition(new(Technician, Clock), EventTrigger.Start);
        if (status == EventStatus.Waiting) value.Transition(new(Technician, Clock), EventTrigger.Wait);
        if (status == EventStatus.Closed) value.Transition(new(Dispatcher, Clock), EventTrigger.Close);
        return value;
    }

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 11, 27, 14, 0, 0, TimeSpan.FromHours(2));
    }
}
