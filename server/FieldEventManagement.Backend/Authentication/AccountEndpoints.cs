using System.ComponentModel.DataAnnotations;
using Carter;
using FieldEventManagement.Backend.Persistence.Entities;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using OpenIddict.Abstractions;

namespace FieldEventManagement.Backend.Authentication;

public sealed class AccountEndpoints : ICarterModule
{
    private const int MaximumEmailCharacters = 256;
    private const int MaximumPasswordCharacters = 1024;
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/account/antiforgery", (HttpContext context, IAntiforgery antiforgery) =>
            Results.Ok(new { requestToken = antiforgery.GetAndStoreTokens(context).RequestToken })).AllowAnonymous();
        app.MapPost("/api/v1/account/login", LoginAsync).AllowAnonymous().RequireRateLimiting("login");
    }

    private static async Task<IResult> LoginAsync(HttpContext context, LoginRequest request, IAntiforgery antiforgery,
        SignInManager<AppUser> signIn, UserManager<AppUser> users, HumanSessions sessions,
        IOptions<AuthenticationOptions> options, TimeProvider clock)
    {
        try { await antiforgery.ValidateRequestAsync(context); }
        catch (AntiforgeryValidationException) { return Results.BadRequest(); }
        if (!ValidCredentials(request)) return Results.BadRequest();
        var user = await users.FindByEmailAsync(request.Email);
        if (user is not { IsEnabled: true } || !(await signIn.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true)).Succeeded)
            return Results.Unauthorized();
        var previous = await context.AuthenticateAsync(IdentityConstants.ApplicationScheme);
        if (previous.Principal is not null) await sessions.RevokeAsync(previous.Principal, context.RequestAborted);
        var principal = await signIn.CreateUserPrincipalAsync(user);
        principal.SetAuthorizationId(await sessions.CreateAsync(principal, context.RequestAborted));
        var now = clock.GetUtcNow();
        await context.SignInAsync(IdentityConstants.ApplicationScheme, principal, new AuthenticationProperties
        {
            IssuedUtc = now,
            ExpiresUtc = now + options.Value.SessionLifetime,
            IsPersistent = false,
            AllowRefresh = false
        });
        return Results.NoContent();
    }

    private static bool ValidCredentials(LoginRequest request) =>
        !string.IsNullOrWhiteSpace(request.Email) && request.Email.Length <= MaximumEmailCharacters && new EmailAddressAttribute().IsValid(request.Email)
        && !string.IsNullOrEmpty(request.Password) && request.Password.Length <= MaximumPasswordCharacters;
}

public sealed record LoginRequest(string Email, string Password);
