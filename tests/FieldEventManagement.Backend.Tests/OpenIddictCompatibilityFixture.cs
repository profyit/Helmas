using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;
using OpenIddict.Validation.AspNetCore;

namespace FieldEventManagement.Backend.Tests;

// An isolated compatibility host, not the application's authentication server.
public sealed class OpenIddictCompatibilityFixture : IAsyncLifetime, IAsyncDisposable
{
    public const string Issuer = "https://identity.compatibility.test/";
    public const string InternalOrigin = "https://backend.compatibility.test/";
    public const string ClientId = "compatibility-agent";
    public const string IngestScope = "events.ingest";
    public const string Audience = "field-events-api";
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private readonly string clientSecret = RandomNumberGenerator.GetHexString(32);
    private WebApplication? application;
    private HttpClient? client;

    public HttpClient Client => client ?? throw new InvalidOperationException("Fixture has not started.");

    public async Task InitializeAsync()
    {
        await connection.OpenAsync(CancellationToken.None);
        var builder = WebApplication.CreateBuilder();
        builder.Configuration["AllowedHosts"] = new Uri(Issuer).Host + ";" + new Uri(InternalOrigin).Host;
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddDbContext<CompatibilityDbContext>(options => options.UseSqlite(connection).UseOpenIddict());
        builder.Services.AddOpenIddict()
            .AddCore(options => options.UseEntityFrameworkCore().UseDbContext<CompatibilityDbContext>())
            .AddServer(options =>
            {
                options.SetIssuer(Issuer)
                    .SetTokenEndpointUris("connect/token")
                    .SetJsonWebKeySetEndpointUris(".well-known/jwks")
                    .AllowClientCredentialsFlow()
                    .RegisterScopes(IngestScope)
                    .DisableAccessTokenEncryption()
                    .AddEphemeralEncryptionKey()
                    .AddEphemeralSigningKey();
                options.UseAspNetCore().EnableTokenEndpointPassthrough();
            })
            .AddValidation(options =>
            {
                options.UseLocalServer();
                options.AddAudiences(Audience);
                options.UseAspNetCore();
            });
        builder.Services.AddAuthentication(OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme);
        builder.Services.AddAuthorizationBuilder().AddPolicy("ingestion", policy => policy
            .RequireAuthenticatedUser().RequireAssertion(context => context.User.HasScope(IngestScope)));

        application = builder.Build();
        application.UseAuthentication();
        application.UseAuthorization();
        application.MapPost("/connect/token", (HttpContext context) =>
        {
            var request = context.GetOpenIddictServerRequest()
                ?? throw new InvalidOperationException("OpenIddict did not validate the token request.");
            var identity = new ClaimsIdentity(OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
            identity.SetClaim(OpenIddictConstants.Claims.Subject, request.ClientId);
            var principal = new ClaimsPrincipal(identity);
            principal.SetScopes(request.GetScopes());
            principal.SetResources(Audience);
            return Results.SignIn(principal, authenticationScheme: OpenIddictServerAspNetCoreDefaults.AuthenticationScheme);
        });
        application.MapGet("/protected", (ClaimsPrincipal principal) => TypedResults.Ok(new
        {
            subject = principal.GetClaim(OpenIddictConstants.Claims.Subject)
        })).RequireAuthorization("ingestion");

        await using (var scope = application.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<CompatibilityDbContext>().Database.EnsureCreatedAsync(CancellationToken.None);
            await scope.ServiceProvider.GetRequiredService<IOpenIddictApplicationManager>().CreateAsync(
                new OpenIddictApplicationDescriptor
                {
                    ClientId = ClientId,
                    ClientSecret = clientSecret,
                    Permissions =
                    {
                        OpenIddictConstants.Permissions.Endpoints.Token,
                        OpenIddictConstants.Permissions.GrantTypes.ClientCredentials,
                        OpenIddictConstants.Permissions.Prefixes.Scope + IngestScope
                    }
                }, CancellationToken.None);
        }
        await application.StartAsync(CancellationToken.None);
        client = application.GetTestClient();
        client.BaseAddress = new Uri(Issuer);
    }

    public async Task<HttpResponseMessage> RequestTokenAsync(bool validSecret = true, string scope = IngestScope, string endpoint = "connect/token")
    {
        using var content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = OpenIddictConstants.GrantTypes.ClientCredentials,
            ["client_id"] = ClientId,
            ["client_secret"] = validSecret ? clientSecret : "incorrect-secret",
            ["scope"] = scope
        });
        return await Client.PostAsync(endpoint, content, CancellationToken.None);
    }

    public async Task DisposeAsync()
    {
        client?.Dispose();
        if (application is not null)
        {
            await application.DisposeAsync();
        }
        await connection.DisposeAsync();
    }

    ValueTask IAsyncDisposable.DisposeAsync() => new(DisposeAsync());

    public sealed class CompatibilityDbContext(DbContextOptions<CompatibilityDbContext> options) : DbContext(options);
}
