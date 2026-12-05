using FieldEventManagement.Contracts;

namespace FieldEventManagement.Backend.Domain.Events;

public sealed class FieldEvent
{
    private readonly List<EventHistory> history = [];
    private readonly List<EventComment> comments = [];
    private FieldEvent() { }

    public Guid Id { get; private set; }
    public Guid MessageId { get; private set; }
    public string SourceId { get; private set; } = "";
    public string ExternalEventId { get; private set; } = "";
    public string PayloadHash { get; private set; } = "";
    public string Type { get; private set; } = "";
    public string Title { get; private set; } = "";
    public string? Description { get; private set; }
    public string? LocationLabel { get; private set; }
    public decimal? Latitude { get; private set; }
    public decimal? Longitude { get; private set; }
    public EventPriority Priority { get; private set; }
    public EventStatus Status { get; private set; }
    public string? AssignedTechnicianId { get; private set; }
    public DateTimeOffset OccurredAtUtc { get; private set; }
    public DateTimeOffset ReceivedAtUtc { get; private set; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }
    public long Revision { get; private set; }
    public byte[] RowVersion { get; private set; } = [];
    public IReadOnlyCollection<EventHistory> History => history.AsReadOnly();
    public IReadOnlyCollection<EventComment> Comments => comments.AsReadOnly();

    public static FieldEvent Create(EventOrigin origin, EventDetails details, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(origin);
        ArgumentNullException.ThrowIfNull(details);
        ArgumentNullException.ThrowIfNull(clock);
        ValidateOrigin(origin);
        ValidateDetails(details);
        var occurred = UtcOccurrence(details);
        var now = clock.GetUtcNow().ToUniversalTime();
        var value = new FieldEvent
        {
            Id = Guid.CreateVersion7(now),
            MessageId = origin.MessageId,
            SourceId = origin.SourceId,
            ExternalEventId = origin.ExternalEventId,
            PayloadHash = origin.PayloadHash,
            Type = details.Type,
            Title = details.Title,
            Description = details.Description,
            LocationLabel = details.LocationLabel,
            Latitude = details.Latitude,
            Longitude = details.Longitude,
            Priority = details.Priority,
            Status = EventStatus.New,
            OccurredAtUtc = occurred,
            ReceivedAtUtc = now,
            UpdatedAtUtc = now,
            Revision = 1
        };
        value.history.Add(EventHistory.Creation(value, origin, now));
        return value;
    }

    private static void ValidateOrigin(EventOrigin origin)
    {
        if (origin.MessageId == Guid.Empty) throw new ArgumentException("MessageId is required.", nameof(origin));
        Identifier(origin.SourceId, IngestionLimits.SourceId);
        Identifier(origin.ExternalEventId, IngestionLimits.ExternalEventId);
        Identifier(origin.MachineActorId, EventLimits.UserId);
        ValidateFingerprint(origin);
    }

    private static void ValidateFingerprint(EventOrigin origin)
    {
        if (origin.PayloadHash is null || origin.PayloadHash.Length != IngestionLimits.Hash || origin.PayloadHash.Any(character => !char.IsAsciiHexDigit(character)))
            throw new ArgumentException("A SHA-256 hex fingerprint is required.", nameof(origin));
    }

    private static void ValidateDetails(EventDetails details)
    {
        Text(details.Type, IngestionLimits.Type);
        Text(details.Title, IngestionLimits.Title);
        OptionalText(details.Description, IngestionLimits.Description);
        OptionalText(details.LocationLabel, IngestionLimits.LocationLabel);
        if (!Enum.IsDefined(details.Priority)) throw new ArgumentOutOfRangeException(nameof(details));
        ValidateCoordinates(details);
    }

    private static void ValidateCoordinates(EventDetails details)
    {
        if (details.Latitude.HasValue != details.Longitude.HasValue
            || !ValidCoordinate(details.Latitude, 90) || !ValidCoordinate(details.Longitude, 180))
            throw new ArgumentException("Coordinates must be a valid pair with at most six fractional digits.", nameof(details));
    }

    private static bool ValidCoordinate(decimal? value, decimal maximum) => value is null
        || value >= -maximum && value <= maximum && decimal.Round(value.Value, 6) == value.Value;

    private static DateTimeOffset UtcOccurrence(EventDetails details)
    {
        var occurred = details.OccurredAtUtc.ToUniversalTime();
        if (occurred.Ticks % TimeSpan.TicksPerMillisecond != 0)
            throw new ArgumentException("Occurrence time requires millisecond precision or coarser.", nameof(details));
        return occurred;
    }

    public void Assign(EventMutation mutation, string technicianId, bool technicianEnabled)
    {
        Require(mutation.Actor, EventTrigger.Assign);
        Technician(technicianId, technicianEnabled);
        var old = Status;
        AssignedTechnicianId = technicianId;
        EventStateMachine.Create(() => Status, status => Status = status).Fire(EventTrigger.Assign);
        Record(mutation, new(EventAction.Assign, old, null, Priority));
    }

    public void Reassign(EventMutation mutation, string technicianId, bool technicianEnabled, string? reason = null)
    {
        RequireDispatcher(mutation.Actor);
        if (Status is not (EventStatus.Assigned or EventStatus.InProgress or EventStatus.Waiting))
            throw new InvalidOperationException("Reassignment requires an assigned active event.");
        Technician(technicianId, technicianEnabled);
        if (technicianId == AssignedTechnicianId) throw new InvalidOperationException("The technician is already assigned.");
        OptionalText(reason, EventLimits.Reason);
        var old = AssignedTechnicianId;
        AssignedTechnicianId = technicianId;
        Record(mutation, new(EventAction.Reassign, Status, old, Priority, reason));
    }

    public void Transition(EventMutation mutation, EventTrigger trigger, string? reason = null)
    {
        if (trigger == EventTrigger.Assign) throw new InvalidOperationException("Use Assign to set the technician atomically.");
        Require(mutation.Actor, trigger);
        OptionalText(reason, EventLimits.Reason);
        var old = Status;
        EventStateMachine.Create(() => Status, status => Status = status).Fire(trigger);
        Record(mutation, new(Action(trigger), old, AssignedTechnicianId, Priority, reason));
    }

    public void ChangePriority(EventMutation mutation, EventPriority priority)
    {
        RequireDispatcher(mutation.Actor);
        Active();
        if (!Enum.IsDefined(priority)) throw new ArgumentOutOfRangeException(nameof(priority));
        if (priority == Priority) return;
        var old = Priority;
        Priority = priority;
        Record(mutation, new(EventAction.ChangePriority, Status, AssignedTechnicianId, old, null));
    }

    public EventComment AddComment(EventMutation mutation, string text, Guid? commentId = null)
    {
        Active();
        if (!Human(mutation.Actor) || (mutation.Actor.Role != ActorRole.Dispatcher && mutation.Actor.UserId != AssignedTechnicianId))
            throw new UnauthorizedAccessException("The actor cannot comment on this event.");
        Text(text, EventLimits.Comment);
        var comment = EventComment.Create(Id, mutation.Actor.UserId, text, mutation.Clock.GetUtcNow().ToUniversalTime(), commentId);
        comments.Add(comment);
        Record(mutation, new(EventAction.AddComment, Status, AssignedTechnicianId, Priority, null));
        return comment;
    }

    public static EventAction[] AllowedActions(EventStatus status, string? assignee, EventActor actor)
    {
        if (!Human(actor)) return [];
        var actions = EventStateMachine.Create(status).PermittedTriggers.Where(trigger => Authorized(actor, trigger, assignee))
            .Select(Action).ToList();
        if (status is not (EventStatus.Closed or EventStatus.Cancelled))
            AddEditingActions(actions, status, assignee, actor);
        return [.. actions];
    }

    private static void AddEditingActions(List<EventAction> actions, EventStatus status, string? assignee, EventActor actor)
    {
        if (actor.Role == ActorRole.Dispatcher)
        {
            actions.Add(EventAction.ChangePriority);
            if (status != EventStatus.New) actions.Add(EventAction.Reassign);
        }
        if (actor.Role == ActorRole.Dispatcher || assignee == actor.UserId) actions.Add(EventAction.AddComment);
    }

    public static EventAction Action(EventTrigger trigger) => trigger switch
    {
        EventTrigger.Assign => EventAction.Assign,
        EventTrigger.Start => EventAction.Start,
        EventTrigger.Wait => EventAction.Wait,
        EventTrigger.Resume => EventAction.Resume,
        EventTrigger.Close => EventAction.Close,
        EventTrigger.Cancel => EventAction.Cancel,
        _ => throw new ArgumentOutOfRangeException(nameof(trigger))
    };

    public void RecordRequest(EventMutation mutation, EventAction action)
    {
        if (!Human(mutation.Actor) || !PermitsRequestAction(mutation.Actor.Role, action))
            throw new UnauthorizedAccessException("The request action is not permitted.");
        if (!AllowsRequestAction(action))
            throw new InvalidOperationException("The request action is not valid for this event state.");
        Record(mutation, new(action, Status, AssignedTechnicianId, Priority, null));
    }

    private bool AllowsRequestAction(EventAction action) => action == EventAction.RequestApproved
        ? Status == EventStatus.Assigned : Status == EventStatus.New && AssignedTechnicianId is null;

    private static bool PermitsRequestAction(ActorRole role, EventAction action) => role switch
    {
        ActorRole.Technician => action is EventAction.RequestCreated or EventAction.RequestWithdrawn,
        ActorRole.Dispatcher => action is EventAction.RequestApproved or EventAction.RequestRejected,
        _ => false
    };

    private void Require(EventActor actor, EventTrigger trigger)
    {
        if (!Authorized(actor, trigger, AssignedTechnicianId)) throw new UnauthorizedAccessException("The actor cannot perform this event action.");
        if (!EventStateMachine.Create(Status).CanFire(trigger)) throw new InvalidOperationException("The transition is not allowed in the current state.");
    }

    private static bool Authorized(EventActor actor, EventTrigger trigger, string? assignee) => Human(actor) &&
        (actor.Role == ActorRole.Dispatcher || (actor.UserId == assignee
            && trigger is EventTrigger.Start or EventTrigger.Wait or EventTrigger.Resume));

    private static bool Human(EventActor actor) => actor.IsEnabled && Enum.IsDefined(actor.Role)
        && !string.IsNullOrWhiteSpace(actor.UserId) && actor.UserId.Length <= EventLimits.UserId;

    private static void RequireDispatcher(EventActor actor)
    {
        if (!Human(actor) || actor.Role != ActorRole.Dispatcher) throw new UnauthorizedAccessException("Dispatcher access is required.");
    }

    private void Active()
    {
        if (Status is EventStatus.Closed or EventStatus.Cancelled) throw new InvalidOperationException("The event is read-only.");
    }

    private static void Technician(string id, bool enabled)
    {
        Identifier(id, EventLimits.UserId);
        if (!enabled) throw new InvalidOperationException("The technician is disabled.");
    }

    private void Record(EventMutation mutation, EventChange change)
    {
        var entry = EventHistory.Create(this, mutation, change);
        UpdatedAtUtc = entry.CreatedAtUtc;
        Revision = checked(Revision + 1);
        history.Add(entry);
    }

    private static void Identifier(string value, int maximum)
    {
        Text(value, maximum);
        if (value != value.Trim()) throw new ArgumentException("Identifiers cannot contain edge whitespace.");
    }
    private static void Text(string value, int maximum)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > maximum) throw new ArgumentException("Text is missing or exceeds its field limit.");
    }
    private static void OptionalText(string? value, int maximum)
    {
        if (value?.Length > maximum) throw new ArgumentException("Text exceeds its field limit.");
    }
}
