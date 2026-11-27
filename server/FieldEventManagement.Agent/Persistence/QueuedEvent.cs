namespace FieldEventManagement.Agent.Persistence;

public enum QueueStatus { Pending = 1, Processing = 2, Delivered = 3, DeadLetter = 4 }

public sealed class QueuedEvent
{
    public Guid MessageId { get; set; }
    public required string SourceId { get; set; }
    public required string ExternalEventId { get; set; }
    public required string PayloadJson { get; set; }
    public long PayloadBytes { get; set; }
    public QueueStatus Status { get; set; } = QueueStatus.Pending;
    public int Attempts { get; set; }
    public DateTimeOffset AcceptedAtUtc { get; set; }
    public DateTimeOffset NextAttemptAtUtc { get; set; }
    public string? LeaseOwner { get; set; }
    public DateTimeOffset? LeaseExpiresAtUtc { get; set; }
    public DateTimeOffset? DeliveredAtUtc { get; set; }
    public string? LastErrorCode { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
}
