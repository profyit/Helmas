namespace FieldEventManagement.Agent.Persistence;

public sealed class IngestionReceipt
{
    public Guid MessageId { get; set; }
    public required string SourceId { get; set; }
    public required string ExternalEventId { get; set; }
    public required string PayloadHash { get; set; }
    public DateTimeOffset AcceptedAtUtc { get; set; }
}
