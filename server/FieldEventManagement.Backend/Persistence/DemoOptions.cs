namespace FieldEventManagement.Backend.Persistence;

public sealed class DemoOptions
{
    public bool Enabled { get; set; }
    public string DispatcherEmail { get; set; } = "";
    public string DispatcherPassword { get; set; } = "";
    public string TechnicianEmail { get; set; } = "";
    public string TechnicianPassword { get; set; } = "";
    public string SecondTechnicianEmail { get; set; } = "";
    public string SecondTechnicianPassword { get; set; } = "";
    public string AgentClientId { get; set; } = "";
    public string AgentClientSecret { get; set; } = "";
    public string SourceId { get; set; } = "";
    public string SourceDisplayName { get; set; } = "";
    public string SpaClientId { get; set; } = "";
    public string SpaRedirectUri { get; set; } = "";
    public string SpaPostLogoutRedirectUri { get; set; } = "";
}
