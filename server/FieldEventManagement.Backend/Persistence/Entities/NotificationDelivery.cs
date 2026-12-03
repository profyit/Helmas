namespace FieldEventManagement.Backend.Persistence.Entities;

public enum NotificationDeliveryStage { Pending = 1, Processing = 2, Sent = 3, Disabled = 4, Failed = 5 }
public sealed class NotificationDelivery
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid NotificationId { get; set; }
    public Guid SubscriptionId { get; set; }
    public required string UserId { get; set; }
    public NotificationDeliveryStage Stage { get; set; } = NotificationDeliveryStage.Pending;
    public int Attempts { get; set; }
    public DateTimeOffset NextAttemptAtUtc { get; set; }
    public string? LastErrorCode { get; set; }
    public DateTimeOffset? ProviderAcceptedAtUtc { get; set; }
    public string? LeaseOwner { get; set; }
    public DateTimeOffset? LeaseExpiresAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

