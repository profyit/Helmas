using System.Security.Cryptography.X509Certificates;
using System.Threading.RateLimiting;
using FieldEventManagement.Backend.Persistence;
using FieldEventManagement.Backend.Persistence.Entities;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Timeouts;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using OpenIddict.Abstractions;
using OpenIddict.Server;
using OpenIddict.Validation;
using OpenIddict.Validation.AspNetCore;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace FieldEventManagement.Backend.Authentication;

public static class AuthenticationRegistration
{
    public static void AddApplicationAuthentication(this WebApplicationBuilder builder)
    {
        var services = builder.Services;
        services.AddOptions<AuthenticationOptions>().BindConfiguration("Authentication").ValidateOnStart();
        services.AddSingleton<IValidateOptions<AuthenticationOptions>, AuthenticationOptionsValidator>();
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<HumanSessions>();
        services.AddScoped<IAuthorizationHandler, HumanSessionHandler>();
        AddHumanIdentity(services);
        AddIssuer(builder);
        AddAuthorizationPolicies(services);
        AddRequestProtection(services);
    }

    private static void AddHumanIdentity(IServiceCollection services)
    {
        services.AddIdentityCore<AppUser>(options =>
        {
            options.ClaimsIdentity.UserIdClaimType = Claims.Subject;
            options.ClaimsIdentity.UserNameClaimType = Claims.Name;
            options.ClaimsIdentity.RoleClaimType = Claims.Role;
            options.User.RequireUniqueEmail = true;
        }).AddRoles<IdentityRole>().AddEntityFrameworkStores<AppDbContext>().AddSignInManager();
        services.AddAuthentication(options =>
        {
            options.DefaultAuthenticateScheme = OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme;
            options.DefaultChallengeScheme = OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme;
        }).AddIdentityCookies();
        services.ConfigureApplicationCookie(options =>
        {
            options.Cookie.Name = "__Host-FieldEvents.Login";
            options.Cookie.HttpOnly = true;
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.SlidingExpiration = false;
        });
        services.Configure<SecurityStampValidatorOptions>(options => options.OnRefreshingPrincipal = context =>
        {
            if (context.NewPrincipal is not null && context.CurrentPrincipal is not null)
                context.NewPrincipal.SetAuthorizationId(context.CurrentPrincipal.GetAuthorizationId());
            return Task.CompletedTask;
        });
    }

    private static void AddIssuer(WebApplicationBuilder builder)
    {
        var services = builder.Services;
        services.AddOpenIddict().AddCore(options => options.UseEntityFrameworkCore().UseDbContext<AppDbContext>())
            .AddServer(options =>
            {
                options.SetAuthorizationEndpointUris("connect/authorize")
                    .SetTokenEndpointUris("connect/token").SetEndSessionEndpointUris("connect/logout")
                    .SetRevocationEndpointUris("connect/revoke").SetJsonWebKeySetEndpointUris(".well-known/jwks")
                    .AllowAuthorizationCodeFlow().AllowRefreshTokenFlow().AllowClientCredentialsFlow()
                    .RequireProofKeyForCodeExchange().RegisterScopes(Scopes.Profile, Scopes.Roles, AuthPolicies.HumanScope, AuthPolicies.IngestScope)
                    .SetRefreshTokenReuseLeeway(TimeSpan.Zero).DisableAccessTokenEncryption();
                if (builder.Environment.IsDevelopment()) options.AddDevelopmentSigningCertificate().AddDevelopmentEncryptionCertificate();
                options.UseAspNetCore().EnableAuthorizationEndpointPassthrough().EnableTokenEndpointPassthrough().EnableEndSessionEndpointPassthrough();
            }).AddValidation(options =>
            {
                options.UseLocalServer();
                options.EnableAuthorizationEntryValidation();
                options.EnableTokenEntryValidation();
                options.UseAspNetCore();
            });
        services.AddOptions<OpenIddictServerOptions>().Configure<IOptions<AuthenticationOptions>>((options, configured) =>
        {
            var settings = configured.Value;
            options.Issuer = new Uri(settings.Issuer);
            options.AccessTokenLifetime = settings.AccessTokenLifetime;
            options.IdentityTokenLifetime = settings.AccessTokenLifetime;
            options.AuthorizationCodeLifetime = settings.AuthorizationCodeLifetime;
            options.RefreshTokenLifetime = settings.SessionLifetime;
            options.CodeChallengeMethods.Remove(CodeChallengeMethods.Plain);
            if (!string.IsNullOrWhiteSpace(settings.SigningCertificatePath))
                options.SigningCredentials.Add(new X509SigningCredentials(X509CertificateLoader.LoadPkcs12FromFile(
                    settings.SigningCertificatePath, settings.SigningCertificatePassword)));
            if (!string.IsNullOrWhiteSpace(settings.EncryptionCertificatePath))
                options.EncryptionCredentials.Add(new X509EncryptingCredentials(X509CertificateLoader.LoadPkcs12FromFile(
                    settings.EncryptionCertificatePath, settings.EncryptionCertificatePassword)));
        });
        services.AddOptions<OpenIddictValidationOptions>().Configure<IOptions<AuthenticationOptions>>((options, configured) =>
            options.Audiences.Add(configured.Value.Audience));
    }

    private static void AddAuthorizationPolicies(IServiceCollection services)
    {
        services.AddAuthorizationBuilder().SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser()
            .AddRequirements(new HumanSessionRequirement()).Build())
            .AddPolicy(AuthPolicies.Human, policy => policy.RequireAuthenticatedUser().AddRequirements(new HumanSessionRequirement()))
            .AddPolicy(AuthPolicies.Dispatcher, policy => policy.RequireAuthenticatedUser().RequireRole(IdentityRoles.Dispatcher).AddRequirements(new HumanSessionRequirement()))
            .AddPolicy(AuthPolicies.Technician, policy => policy.RequireAuthenticatedUser().RequireRole(IdentityRoles.Technician).AddRequirements(new HumanSessionRequirement()))
            .AddPolicy(AuthPolicies.Machine, policy => policy.RequireAuthenticatedUser().RequireAssertion(context =>
                context.User.HasScope(AuthPolicies.IngestScope) && !context.User.HasScope(AuthPolicies.HumanScope)
                && !context.User.HasClaim(claim => claim.Type == Claims.Role)));
    }

    private static void AddRequestProtection(IServiceCollection services)
    {
        services.AddAntiforgery(options =>
        {
            options.HeaderName = "X-CSRF-TOKEN";
            options.Cookie.Name = "__Host-FieldEvents.Antiforgery";
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Strict;
        });
        services.AddRequestTimeouts();
        services.AddOptions<RequestTimeoutOptions>().Configure<IOptions<AuthenticationOptions>>((options, settings) =>
            options.AddPolicy("token-exchange", settings.Value.TokenExchangeTimeout));
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            // Cover validation as well as redemption; the demo has one identity-server instance.
            options.AddPolicy("token-exchange", context =>
            {
                var settings = context.RequestServices.GetRequiredService<IOptions<AuthenticationOptions>>().Value;
                return RateLimitPartition.GetConcurrencyLimiter("token-exchange", _ => new ConcurrencyLimiterOptions
                {
                    PermitLimit = 1,
                    QueueLimit = settings.TokenExchangeQueueLimit,
                    QueueProcessingOrder = QueueProcessingOrder.OldestFirst
                });
            });
            options.AddPolicy("login", context =>
            {
                var settings = context.RequestServices.GetRequiredService<IOptions<AuthenticationOptions>>().Value;
                return RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ =>
                    new FixedWindowRateLimiterOptions { PermitLimit = settings.LoginPermitLimit, Window = settings.LoginWindow, QueueLimit = 0 });
            });
        });
    }
}
