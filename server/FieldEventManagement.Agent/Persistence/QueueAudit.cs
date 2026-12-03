namespace FieldEventManagement.Agent.Persistence;

public enum QueueAuditAction { Claimed = 1, RetryScheduled = 2, Delivered = 3, DeadLettered = 4, OperatorReplayed = 5 }

public sealed class QueueAudit
{
    public long Id { get; set; }
    public Guid MessageId { get; set; }
    public DateTimeOffset AtUtc { get; set; }
    public required QueueAuditAction Action { get; set; }
    public required string Actor { get; set; }
    public string? ErrorCode { get; set; }
    public int Attempt { get; set; }
}
