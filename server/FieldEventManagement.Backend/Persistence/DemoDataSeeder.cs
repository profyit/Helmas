using System.ComponentModel.DataAnnotations;
using FieldEventManagement.Backend.Persistence.Entities;
using FieldEventManagement.Contracts;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace FieldEventManagement.Backend.Persistence;

public sealed class DemoDataSeeder(AppDbContext database, UserManager<AppUser> users, RoleManager<IdentityRole> roles,
    IOpenIddictApplicationManager applications, IOpenIddictScopeManager scopes, IOptions<DemoOptions> options)
{
    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        var settings = options.Value;
        if (!settings.Enabled) return;
        Validate(settings);
        foreach (var role in new[] { IdentityRoles.Dispatcher, IdentityRoles.Technician })
            if (!await roles.RoleExistsAsync(role)) Require(await roles.CreateAsync(new IdentityRole(role)));
        await SeedUserAsync(settings.DispatcherEmail, settings.DispatcherPassword, IdentityRoles.Dispatcher);
        await SeedUserAsync(settings.TechnicianEmail, settings.TechnicianPassword, IdentityRoles.Technician);
        await SeedUserAsync(settings.SecondTechnicianEmail, settings.SecondTechnicianPassword, IdentityRoles.Technician);

        if (await scopes.FindByNameAsync("events.ingest", cancellationToken) is null)
            await scopes.CreateAsync(new OpenIddictScopeDescriptor { Name = "events.ingest", Resources = { "field-events-api" } }, cancellationToken);
        if (await scopes.FindByNameAsync(Authentication.AuthPolicies.HumanScope, cancellationToken) is null)
            await scopes.CreateAsync(new OpenIddictScopeDescriptor { Name = Authentication.AuthPolicies.HumanScope, Resources = { "field-events-api" } }, cancellationToken);
        var spaDescriptor = new OpenIddictApplicationDescriptor
        {
            ClientId = settings.SpaClientId,
            ClientType = ClientTypes.Public,
            ConsentType = ConsentTypes.Implicit,
            RedirectUris = { new Uri(settings.SpaRedirectUri) },
            PostLogoutRedirectUris = { new Uri(settings.SpaPostLogoutRedirectUri) },
            Permissions = { Permissions.Endpoints.Authorization, Permissions.Endpoints.Token, Permissions.Endpoints.EndSession, Permissions.Endpoints.Revocation,
                    Permissions.GrantTypes.AuthorizationCode, Permissions.GrantTypes.RefreshToken, Permissions.ResponseTypes.Code,
                    Permissions.Scopes.Profile, Permissions.Scopes.Roles, Permissions.Prefixes.Scope + Authentication.AuthPolicies.HumanScope },
            Requirements = { Requirements.Features.ProofKeyForCodeExchange }
        };
        var spa = await applications.FindByClientIdAsync(settings.SpaClientId, cancellationToken);
        if (spa is null) await applications.CreateAsync(spaDescriptor, cancellationToken);
        else await applications.UpdateAsync(spa, spaDescriptor, cancellationToken);
        var application = await applications.FindByClientIdAsync(settings.AgentClientId, cancellationToken);
        if (application is null)
            application = await applications.CreateAsync(new OpenIddictApplicationDescriptor
            {
                ClientId = settings.AgentClientId,
                ClientSecret = settings.AgentClientSecret,
                ClientType = ClientTypes.Confidential,
                Permissions = { Permissions.Endpoints.Token, Permissions.GrantTypes.ClientCredentials, Permissions.Prefixes.Scope + "events.ingest" }
            }, cancellationToken);
        else if (!await applications.ValidateClientSecretAsync(application, settings.AgentClientSecret, cancellationToken))
            throw new InvalidOperationException("Demo:AgentClientSecret does not match the existing client. Existing credentials were preserved.");

        if (await database.EventSources.FindAsync([settings.SourceId], cancellationToken) is null)
            database.EventSources.Add(new EventSource { Id = settings.SourceId, DisplayName = settings.SourceDisplayName });
        var applicationId = (await applications.GetIdAsync(application, cancellationToken))!;
        var grant = await database.AgentSourceGrants.FindAsync([settings.AgentClientId, settings.SourceId], cancellationToken);
        if (grant is null)
            database.AgentSourceGrants.Add(new AgentSourceGrant
            {
                AgentClientId = settings.AgentClientId,
                SourceId = settings.SourceId,
                ApplicationId = applicationId
            });
        else if (!string.Equals(grant.ApplicationId, applicationId, StringComparison.Ordinal))
            throw new InvalidOperationException("The existing demo source grant refers to a different application. Existing records were preserved.");
        await database.SaveChangesAsync(cancellationToken);
    }

    private async Task SeedUserAsync(string email, string password, string role)
    {
        var user = await users.FindByEmailAsync(email);
        if (user is null)
        {
            user = new AppUser { UserName = email, Email = email, EmailConfirmed = true };
            Require(await users.CreateAsync(user, password));
        }
        if (!await users.IsInRoleAsync(user, role)) Require(await users.AddToRoleAsync(user, role));
    }

    private static void Require(IdentityResult result)
    {
        if (!result.Succeeded)
            throw new InvalidOperationException($"Demo identity initialization failed: {string.Join(", ", result.Errors.Select(error => error.Code))}.");
    }

    private static void Validate(DemoOptions settings)
    {
        ValidateUsers(settings);
        ValidateSource(settings);
        ValidateClients(settings);
        ValidateRedirects(settings);
    }

    private static void ValidateUsers(DemoOptions settings)
    {
        var emails = new[] { settings.DispatcherEmail, settings.TechnicianEmail, settings.SecondTechnicianEmail };
        if (emails.Any(email => !new EmailAddressAttribute().IsValid(email)) || emails.Distinct(StringComparer.OrdinalIgnoreCase).Count() != emails.Length)
            throw new InvalidOperationException("Demo email fields must contain three distinct valid addresses.");
        if (new[] { settings.DispatcherPassword, settings.TechnicianPassword, settings.SecondTechnicianPassword, settings.AgentClientSecret }.Any(string.IsNullOrWhiteSpace))
            throw new InvalidOperationException("Demo password fields and AgentClientSecret must be supplied securely.");
    }

    private static void ValidateSource(DemoOptions settings)
    {
        if (string.IsNullOrWhiteSpace(settings.SourceId) || settings.SourceId != settings.SourceId.Trim() || settings.SourceId.Length > IngestionLimits.SourceId
            || string.IsNullOrWhiteSpace(settings.SourceDisplayName) || settings.SourceDisplayName.Length > IngestionLimits.Title
)
            throw new InvalidOperationException("Demo source and client identifier fields are invalid.");
    }

    private static void ValidateClients(DemoOptions settings)
    {
        if (string.IsNullOrWhiteSpace(settings.AgentClientId) || settings.AgentClientId.Length > StorageLimits.ClientId
            || string.IsNullOrWhiteSpace(settings.SpaClientId) || settings.SpaClientId.Length > StorageLimits.ClientId
            || settings.AgentClientId == settings.SpaClientId)
            throw new InvalidOperationException("Demo source and client identifier fields are invalid.");
    }

    private static void ValidateRedirects(DemoOptions settings)
    {
        foreach (var redirect in new[] { settings.SpaRedirectUri, settings.SpaPostLogoutRedirectUri })
            if (!Uri.TryCreate(redirect, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps
                || !string.IsNullOrEmpty(uri.UserInfo) || !string.IsNullOrEmpty(uri.Fragment) || !string.IsNullOrEmpty(uri.Query))
                throw new InvalidOperationException("Demo redirect fields must contain exact HTTPS URLs without credentials, queries or fragments.");
    }
}
