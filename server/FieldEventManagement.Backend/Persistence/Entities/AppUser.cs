namespace FieldEventManagement.Backend.Persistence.Entities;

public sealed class AppUser : Microsoft.AspNetCore.Identity.IdentityUser
{
    public bool IsEnabled { get; set; } = true;
}

