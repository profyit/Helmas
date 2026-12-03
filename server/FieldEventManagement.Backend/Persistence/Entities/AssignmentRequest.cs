namespace FieldEventManagement.Backend.Persistence.Entities;

public enum AssignmentRequestStatus { Pending = 1, Approved = 2, Rejected = 3, Withdrawn = 4 }
public sealed class AssignmentRequest
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid EventId { get; set; }
    public required string TechnicianId { get; set; }
    public AssignmentRequestStatus Status { get; set; } = AssignmentRequestStatus.Pending;
    public DateTimeOffset RequestedAtUtc { get; set; }
    public DateTimeOffset? DecidedAtUtc { get; set; }
    public string? DecidedByUserId { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

