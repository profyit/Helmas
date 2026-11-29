using FieldEventManagement.Backend.Domain.Events;

namespace FieldEventManagement.Backend.Persistence.Entities;

/// <summary>
/// Reference row for a finite classification. <see cref="Id"/> is the numeric enum
/// value stored by fact tables, <see cref="Code"/> is the stable machine name seeded
/// from the enum, and <see cref="DisplayName"/> is presentation text for database
/// joins (reports and ad-hoc SQL); application responses keep sending the numeric
/// value and the client renders its own label mapping.
/// </summary>
public abstract class LookupRow<TEnum> where TEnum : struct, Enum
{
    public TEnum Id { get; set; }
    public string Code { get; set; } = "";
    public string DisplayName { get; set; } = "";
}

public sealed class EventStatusLookup : LookupRow<EventStatus>;
public sealed class EventPriorityLookup : LookupRow<EventPriority>;
public sealed class EventActionLookup : LookupRow<EventAction>;
public sealed class AuditActorTypeLookup : LookupRow<AuditActorType>;
public sealed class EventCommandKindLookup : LookupRow<EventCommandKind>;
public sealed class CommandResultCodeLookup : LookupRow<CommandResultCode>;
public sealed class AssignmentRequestStatusLookup : LookupRow<AssignmentRequestStatus>;
public sealed class NotificationKindLookup : LookupRow<NotificationKind>;
public sealed class OutboxWorkKindLookup : LookupRow<OutboxWorkKind>;
public sealed class OutboxStageLookup : LookupRow<OutboxStage>;
public sealed class NotificationDeliveryStageLookup : LookupRow<NotificationDeliveryStage>;
