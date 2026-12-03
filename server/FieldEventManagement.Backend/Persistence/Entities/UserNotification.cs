namespace FieldEventManagement.Backend.Persistence.Entities;

public enum NotificationKind { EventCreated = 1, AssignmentChanged = 2, StatusChanged = 3, AssignmentRequested = 4, CommentAdded = 5, RequestDecided = 6, PriorityChanged = 7, EventRemoved = 8 }
public sealed class UserNotification
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public required string UserId { get; set; }
    public Guid? EventId { get; set; }
    public NotificationKind Kind { get; set; }
    public Guid? CommandReceiptId { get; set; }
    public Guid OperationId { get; set; }
    public required string Title { get; set; }
    public required string Message { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? AcknowledgedAtUtc { get; set; }
    public DateTimeOffset? ReadAtUtc { get; set; }
}

