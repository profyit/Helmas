namespace FieldEventManagement.Backend.Persistence.Entities;

public sealed class AgentSourceGrant
{
    public required string AgentClientId { get; set; }
    public required string SourceId { get; set; }
    public required string ApplicationId { get; set; }
    public bool IsEnabled { get; set; } = true;
}

