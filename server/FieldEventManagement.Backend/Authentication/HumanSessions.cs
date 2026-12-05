using System.Security.Claims;
using FieldEventManagement.Backend.Persistence;
using FieldEventManagement.Backend.Persistence.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace FieldEventManagement.Backend.Authentication;

public sealed class HumanSessions(IOpenIddictAuthorizationManager authorizations, IOpenIddictApplicationManager applications,
    UserManager<AppUser> users, IOptions<AuthenticationOptions> options, TimeProvider clock, AppDbContext database)
{
    /// <summary>Creates the authorization ID used to identify the human session and its push bindings.</summary>
    public async Task<string> CreateAsync(ClaimsPrincipal principal, CancellationToken cancellationToken)
    {
        var application = await applications.FindByClientIdAsync(options.Value.SpaClientId, cancellationToken)
            ?? throw new InvalidOperationException("The configured SPA client is not provisioned.");
        var authorization = await authorizations.CreateAsync(principal.Identity as ClaimsIdentity
                ?? throw new InvalidOperationException("A human identity is required."),
            principal.GetClaim(Claims.Subject)!, (await applications.GetIdAsync(application, cancellationToken))!,
            AuthorizationTypes.Permanent, [Scopes.OpenId, Scopes.OfflineAccess, Scopes.Profile, Scopes.Roles, AuthPolicies.HumanScope], cancellationToken);
        return (await authorizations.GetIdAsync(authorization, cancellationToken))!;
    }

    public async Task<HumanSession?> FindEligibleAsync(ClaimsPrincipal principal, CancellationToken cancellationToken)
    {
        var id = principal.GetAuthorizationId();
        var subject = principal.GetClaim(Claims.Subject);
        if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(subject)) return null;
        return await FindEligibleAsync(id, subject, cancellationToken);
    }

    /// <summary>Requires valid authorization, matching subject, fixed session lifetime and an enabled user.</summary>
    public async Task<HumanSession?> FindEligibleAsync(string id, string subject, CancellationToken cancellationToken)
    {
        if (!await database.Set<OpenIddict.EntityFrameworkCore.Models.OpenIddictEntityFrameworkCoreAuthorization>().AnyAsync(value =>
            value.Id == id && value.Subject == subject && value.Status == Statuses.Valid, cancellationToken)) return null;
        var authorization = await authorizations.FindByIdAsync(id, cancellationToken);
        if (!await MatchesAuthorizationAsync(authorization, subject, cancellationToken)) return null;
        var created = await authorizations.GetCreationDateAsync(authorization!, cancellationToken);
        if (!created.HasValue || created.Value + options.Value.SessionLifetime <= clock.GetUtcNow()) return null;
        var user = await users.FindByIdAsync(subject);
        return user is { IsEnabled: true } ? new HumanSession(id, user, created.Value + options.Value.SessionLifetime) : null;
    }

    private async Task<bool> MatchesAuthorizationAsync(object? authorization, string subject, CancellationToken cancellationToken) =>
        authorization is not null && await authorizations.HasStatusAsync(authorization, Statuses.Valid, cancellationToken)
        && string.Equals(subject, await authorizations.GetSubjectAsync(authorization, cancellationToken), StringComparison.Ordinal);

    /// <summary>Confirms durable authorization revocation before revoking the session's push bindings.</summary>
    public async Task RevokeAsync(ClaimsPrincipal principal, CancellationToken cancellationToken)
    {
        var id = principal.GetAuthorizationId();
        if (string.IsNullOrEmpty(id)) return;
        var authorization = await authorizations.FindByIdAsync(id, cancellationToken);
        if (authorization is null || !string.Equals(principal.GetClaim(Claims.Subject),
            await authorizations.GetSubjectAsync(authorization, cancellationToken), StringComparison.Ordinal)) return;
        if (!await authorizations.TryRevokeAsync(authorization, cancellationToken)
            || !await database.Set<OpenIddict.EntityFrameworkCore.Models.OpenIddictEntityFrameworkCoreAuthorization>().AnyAsync(value =>
                value.Id == id && value.Status == Statuses.Revoked, cancellationToken))
            throw new InvalidOperationException("Session revocation could not be persisted.");
        var now = clock.GetUtcNow();
        await database.PushSessionBindings.Where(binding => binding.SessionId == id && binding.RevokedAtUtc == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(binding => binding.RevokedAtUtc, now), cancellationToken);
    }
}

public sealed record HumanSession(string Id, AppUser User, DateTimeOffset ExpiresAtUtc);
