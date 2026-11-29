using FieldEventManagement.Backend.Domain.Events;

namespace FieldEventManagement.Backend.Persistence.Entities;

public sealed class CommandReceipt
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public required string ActorUserId { get; set; }
    public Guid OperationId { get; set; }
    public required EventCommandKind CommandKind { get; set; }
    public Guid TargetId { get; set; }
    public required string RequestHash { get; set; }
    public Guid? ResultId { get; set; }
    public required CommandResultCode ResultCode { get; set; }
    public DateTimeOffset CompletedAtUtc { get; set; }
}
