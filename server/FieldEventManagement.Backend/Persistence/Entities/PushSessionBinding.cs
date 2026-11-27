namespace FieldEventManagement.Backend.Persistence.Entities;

public sealed class PushSessionBinding
{
    public Guid SubscriptionId { get; set; }
    public required string SessionId { get; set; }
    public required string UserId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? RevokedAtUtc { get; set; }
}

