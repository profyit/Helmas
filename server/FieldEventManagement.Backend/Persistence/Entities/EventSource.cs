namespace FieldEventManagement.Backend.Persistence.Entities;

public sealed class EventSource
{
    public required string Id { get; set; }
    public required string DisplayName { get; set; }
    public bool IsEnabled { get; set; } = true;
}

