namespace FieldEventManagement.Agent.Persistence;

/// <summary>
/// Reference row for a finite classification. <see cref="Id"/> is the numeric enum
/// value stored by fact rows, <see cref="Code"/> is the stable machine name seeded
/// from the enum, and <see cref="DisplayName"/> is presentation text for database
/// joins; API responses keep carrying only the number. Each host owns its own
/// persistence, so the Backend mirrors this row shape in its own project.
/// </summary>
public abstract class LookupRow<TEnum> where TEnum : struct, Enum
{
    public TEnum Id { get; set; }
    public string Code { get; set; } = "";
    public string DisplayName { get; set; } = "";
}

public sealed class QueueStatusLookup : LookupRow<QueueStatus>;
public sealed class QueueAuditActionLookup : LookupRow<QueueAuditAction>;
