namespace FieldEventManagement.Agent.Authentication;

public sealed class MachineAuthenticationOptions
{
    public string Issuer { get; set; } = "";
    public string ClientId { get; set; } = "";
    public string ClientSecret { get; set; } = "";
    public TimeSpan RenewalSkew { get; set; } = TimeSpan.FromSeconds(30);
}
