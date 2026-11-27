namespace FieldEventManagement.Agent.Persistence;

public sealed class QueueAudit
{
    public long Id { get; set; }
    public Guid MessageId { get; set; }
    public DateTimeOffset AtUtc { get; set; }
    public required string Action { get; set; }
    public required string Actor { get; set; }
    public string? ErrorCode { get; set; }
    public int Attempt { get; set; }
}
