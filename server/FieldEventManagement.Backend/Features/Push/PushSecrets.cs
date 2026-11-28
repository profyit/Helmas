using Microsoft.AspNetCore.DataProtection;

namespace FieldEventManagement.Backend.Features.Push;

public sealed class PushSecrets(IDataProtectionProvider provider)
{
    private readonly IDataProtector protector = provider.CreateProtector("FieldEventManagement.PushSubscription.v1");
    public string Protect(string value) => protector.Protect(value);
    public string Unprotect(string value) => protector.Unprotect(value);
}
