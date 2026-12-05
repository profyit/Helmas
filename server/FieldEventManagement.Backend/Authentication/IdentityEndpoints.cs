using System.Collections.Immutable;
using System.Security.Claims;
using Carter;
using FieldEventManagement.Backend.Features.Push;
using FieldEventManagement.Backend.Persistence;
using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace FieldEventManagement.Backend.Authentication;

public sealed class IdentityEndpoints : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        MapProtocolEndpoints(app);
        MapSessionEndpoints(app);
        MapAuthorizationProbes(app);
    }

    private static void MapProtocolEndpoints(IEndpointRouteBuilder app)
    {
        app.MapMethods("/connect/authorize", ["GET", "POST"], AuthorizeAsync).AllowAnonymous();
        app.MapPost("/connect/token", ExchangeAsync).AllowAnonymous().RequireRateLimiting("token-exchange").WithRequestTimeout("token-exchange");
        app.MapPost("/connect/logout", LogoutAsync).AllowAnonymous();
    }

    private static void MapSessionEndpoints(IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/auth/session", SessionAsync).RequireAuthorization(AuthPolicies.Human);
        app.MapPost("/api/v1/auth/logout", RevokeSessionAsync).RequireAuthorization(AuthPolicies.Human);
    }

    private static void MapAuthorizationProbes(IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/auth/probes/dispatcher", () => Results.NoContent()).RequireAuthorization(AuthPolicies.Dispatcher);
        app.MapGet("/api/v1/auth/probes/technician", () => Results.NoContent()).RequireAuthorization(AuthPolicies.Technician);
        app.MapGet("/api/v1/auth/probes/machine", () => Results.NoContent()).RequireAuthorization(AuthPolicies.Machine);
        MapResourceProbes(app);
    }

    private static void MapResourceProbes(IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/auth/probes/events/{id:guid}", EventAccessAsync).RequireAuthorization(AuthPolicies.Human);
        app.MapGet("/api/v1/auth/probes/sources/{sourceId}", SourceAccessAsync).RequireAuthorization(AuthPolicies.Machine);
    }

    private static async Task<IResult> SessionAsync(HttpContext context, HumanSessions sessions)
    {
        var session = await sessions.FindEligibleAsync(context.User, context.RequestAborted);
        return session is null ? Results.Unauthorized() : Results.Ok(new
        {
            userId = session.User.Id,
            name = session.User.UserName,
            sessionId = session.Id,
            expiresAtUtc = session.ExpiresAtUtc,
            roles = context.User.GetClaims(Claims.Role)
        });
    }
    private static async Task<IResult> RevokeSessionAsync(HttpContext context, HumanSessions sessions, PushSubscriptions subscriptions)
    {
        var session = await sessions.FindEligibleAsync(context.User, context.RequestAborted);
        await sessions.RevokeAsync(context.User, context.RequestAborted);
        if (session is not null)
        {
            var result = await subscriptions.RevokeAsync(session, null, context.RequestAborted);
            context.Response.Headers[PushSubscriptions.UnsubscribeAllowedHeader] = result!.UnsubscribeAllowed ? "true" : "false";
        }
        return Results.NoContent();
    }
    private static async Task<IResult> EventAccessAsync(Guid id, HttpContext context, AppDbContext database)
    {
        var subject = context.User.GetClaim(Claims.Subject);
        var allowed = await database.Events.AnyAsync(value => value.Id == id
            && (context.User.IsInRole(IdentityRoles.Dispatcher) || value.AssignedTechnicianId == subject), context.RequestAborted);
        return allowed ? Results.NoContent() : Results.NotFound();
    }
    private static async Task<IResult> SourceAccessAsync(string sourceId, HttpContext context, AppDbContext database)
    {
        var client = context.User.GetClaim(Claims.Subject);
        var allowed = await database.AgentSourceGrants.AnyAsync(grant => grant.AgentClientId == client && grant.SourceId == sourceId
            && grant.IsEnabled && database.EventSources.Any(source => source.Id == grant.SourceId && source.IsEnabled), context.RequestAborted);
        return allowed ? Results.NoContent() : Results.Forbid();
    }

    private static async Task<IResult> AuthorizeAsync(HttpContext context, HumanSessions sessions,
        SignInManager<Persistence.Entities.AppUser> signIn, IOptions<AuthenticationOptions> settings, TimeProvider clock)
    {
        var request = context.GetOpenIddictServerRequest() ?? throw new InvalidOperationException("A validated authorization request is required.");
        if (!string.Equals(request.ClientId, settings.Value.SpaClientId, StringComparison.Ordinal)) return Denied(Errors.UnauthorizedClient);
        var cookie = await context.AuthenticateAsync(IdentityConstants.ApplicationScheme);
        var session = cookie.Principal is null ? null : await sessions.FindEligibleAsync(cookie.Principal, context.RequestAborted);
        var requiresFreshLogin = RequiresFreshLogin(session, request.MaxAge, settings.Value.SessionLifetime, clock);
        if (ShouldLogin(session, request, requiresFreshLogin))
        {
            return LoginRedirect(request, settings.Value.SpaOrigin);
        }
        var principal = await signIn.CreateUserPrincipalAsync(session!.User);
        principal.SetAuthorizationId(session.Id);
        principal.SetScopes(request.GetScopes());
        PrepareHuman(principal, session, settings.Value, clock);
        return Results.SignIn(principal, authenticationScheme: OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
    }

    private static bool ShouldLogin(HumanSession? session, OpenIddictRequest request, bool requiresFreshLogin) =>
        session is null || request.HasPromptValue(PromptValues.Login) || requiresFreshLogin;

    private static bool RequiresFreshLogin(HumanSession? session, long? maximumAge, TimeSpan sessionLifetime, TimeProvider clock) =>
        session is not null && maximumAge is { } age
        && (clock.GetUtcNow() - (session.ExpiresAtUtc - sessionLifetime)).TotalSeconds > age;

    private static IResult LoginRedirect(OpenIddictRequest request, string spaOrigin)
    {
        if (request.HasPromptValue(PromptValues.None)) return Denied(Errors.LoginRequired);
        var parameters = request.GetParameters().Where(pair => pair.Key is not (Parameters.Prompt or Parameters.MaxAge))
            .ToDictionary(pair => pair.Key, pair => (string?)pair.Value.ToString());
        var returnUrl = QueryHelpers.AddQueryString("/connect/authorize", parameters);
        return Results.Redirect(QueryHelpers.AddQueryString(spaOrigin.TrimEnd('/') + "/sign-in", "returnUrl", returnUrl));
    }

    private static async Task<IResult> ExchangeAsync(HttpContext context, HumanSessions sessions,
        UserManager<Persistence.Entities.AppUser> users, IOpenIddictApplicationManager applications,
        IOptions<AuthenticationOptions> settings, TimeProvider clock)
    {
        var request = context.GetOpenIddictServerRequest() ?? throw new InvalidOperationException("A validated token request is required.");
        if (request.IsClientCredentialsGrantType())
        {
            var application = await applications.FindByClientIdAsync(request.ClientId!, context.RequestAborted)
                ?? throw new InvalidOperationException("The validated client no longer exists.");
            var identity = new ClaimsIdentity(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme, Claims.Name, Claims.Role);
            identity.SetClaim(Claims.Subject, await applications.GetClientIdAsync(application, context.RequestAborted));
            var principal = new ClaimsPrincipal(identity);
            principal.SetScopes(request.GetScopes());
            principal.SetResources(settings.Value.Audience);
            return Results.SignIn(principal, authenticationScheme: OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
        }
        var ticket = await context.AuthenticateAsync(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
        if (ticket.Principal is null) return Denied(Errors.InvalidGrant);
        var session = await sessions.FindEligibleAsync(ticket.Principal, context.RequestAborted);
        if (session is null) return Denied(Errors.InvalidGrant);
        ticket.Principal.SetClaim(Claims.Name, session.User.UserName);
        ticket.Principal.SetClaims(Claims.Role, (await users.GetRolesAsync(session.User)).ToImmutableArray());
        PrepareHuman(ticket.Principal, session, settings.Value, clock);
        return Results.SignIn(ticket.Principal, authenticationScheme: OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
    }

    private static void PrepareHuman(ClaimsPrincipal principal, HumanSession session, AuthenticationOptions settings, TimeProvider clock)
    {
        var remaining = session.ExpiresAtUtc - clock.GetUtcNow();
        principal.SetResources(settings.Audience);
        principal.SetAccessTokenLifetime(remaining < settings.AccessTokenLifetime ? remaining : settings.AccessTokenLifetime);
        principal.SetRefreshTokenLifetime(remaining);
        principal.SetClaim("sid", session.Id);
        principal.SetDestinations(claim => claim.Type switch
        {
            Claims.Subject or Claims.Name or Claims.Role or "sid" => [Destinations.AccessToken, Destinations.IdentityToken],
            _ => []
        });
    }

    private static async Task<IResult> LogoutAsync(HttpContext context, HumanSessions sessions,
        IAntiforgery antiforgery, IOptions<AuthenticationOptions> settings)
    {
        // Only a validated end-session request may reach the antiforgery-protected POST.
        _ = context.GetOpenIddictServerRequest() ?? throw new InvalidOperationException("A validated end-session request is required.");
        try { await antiforgery.ValidateRequestAsync(context); }
        catch (AntiforgeryValidationException) { return Results.BadRequest(); }
        var cookie = await context.AuthenticateAsync(IdentityConstants.ApplicationScheme);
        if (cookie.Principal is not null) await sessions.RevokeAsync(cookie.Principal, context.RequestAborted);
        await context.SignOutAsync(IdentityConstants.ApplicationScheme);
        return Results.SignOut(new AuthenticationProperties { RedirectUri = settings.Value.SpaOrigin.TrimEnd('/') + "/" },
            [OpenIddictServerAspNetCoreDefaults.AuthenticationScheme]);
    }

    private static IResult Denied(string error) => Results.Forbid(new AuthenticationProperties(new Dictionary<string, string?>
    {
        [OpenIddictServerAspNetCoreConstants.Properties.Error] = error,
        [OpenIddictServerAspNetCoreConstants.Properties.ErrorDescription] = "The request cannot be authorized."
    }), [OpenIddictServerAspNetCoreDefaults.AuthenticationScheme]);
}
