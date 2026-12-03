namespace FieldEventManagement.Backend.Persistence.Entities;

public enum OutboxWorkKind { NotificationDelivery = 1, LiveInvalidation = 2 }
public enum OutboxStage { Pending = 1, Processing = 2, AwaitingAcknowledgement = 3, PushPending = 4, Completed = 5, DeadLetter = 6 }
public sealed class OutboxMessage
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public OutboxWorkKind WorkKind { get; set; }
    public Guid? NotificationId { get; set; }
    public Guid OperationId { get; set; }
    public string? Audience { get; set; }
    public string? PayloadJson { get; set; }
    public OutboxStage Stage { get; set; } = OutboxStage.Pending;
    public DateTimeOffset? AcknowledgementEligibleAtUtc { get; set; }
    public DateTimeOffset? AcknowledgementDeadlineUtc { get; set; }
    public int Attempts { get; set; }
    public DateTimeOffset NextAttemptAtUtc { get; set; }
    public string? LeaseOwner { get; set; }
    public DateTimeOffset? LeaseExpiresAtUtc { get; set; }
    public string? LastErrorCode { get; set; }
    public DateTimeOffset? ProcessedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

