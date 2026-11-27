using Microsoft.AspNetCore.Authentication;

namespace FieldEventManagement.Agent.Authentication;

public sealed class SourceAuthenticationOptions : AuthenticationSchemeOptions
{
    public List<SourceCredential> Sources { get; set; } = [];
    public int PermitLimit { get; set; } = 60;
    public TimeSpan Window { get; set; } = TimeSpan.FromMinutes(1);
}

public sealed class SourceCredential
{
    public string SourceId { get; set; } = "";
    public string ApiKeySha256 { get; set; } = "";
    public bool IsEnabled { get; set; } = true;
}
