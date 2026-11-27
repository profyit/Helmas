using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FieldEventManagement.Backend.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace FieldEventManagement.Backend.Tests.Integration;

public sealed class SqlAuthenticationFixture : IAsyncLifetime
{
    public const string Issuer = "https://localhost:5001/";
    public SqlDatabaseFixture Database { get; } = new();
    public AuthenticationClock Clock { get; } = new();
    public WebApplicationFactory<Program> Factory { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await Database.InitializeAsync();
        Factory = new AuthenticationFactory(this);
    }

    public HttpClient Browser() => Factory.CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri(Issuer),
        AllowAutoRedirect = false,
        HandleCookies = true
    });

    public WebApplicationFactory<Program> NewInstance() => new AuthenticationFactory(this);

    public static async Task<string> CsrfAsync(HttpClient browser)
    {
        var value = await browser.GetFromJsonAsync<JsonElement>("api/v1/account/antiforgery", CancellationToken.None);
        return value.GetProperty("requestToken").GetString()!;
    }

    public static async Task<string> LoginAsync(HttpClient browser, string email, string password)
    {
        var csrf = await CsrfAsync(browser);
        using var request = new HttpRequestMessage(HttpMethod.Post, "api/v1/account/login")
        {
            Content = JsonContent.Create(new LoginRequest(email, password))
        };
        request.Headers.Add("X-CSRF-TOKEN", csrf);
        using var response = await browser.SendAsync(request, CancellationToken.None);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Contains(response.Headers.GetValues("Set-Cookie"), cookie => cookie.StartsWith("__Host-FieldEvents.Login=", StringComparison.Ordinal)
            && cookie.Contains("secure", StringComparison.OrdinalIgnoreCase) && cookie.Contains("httponly", StringComparison.OrdinalIgnoreCase));
        return response.Headers.GetValues("Set-Cookie").Single(cookie => cookie.StartsWith("__Host-FieldEvents.Login=", StringComparison.Ordinal)).Split(';')[0];
    }

    public async Task<AuthorizationCode> CodeAsync(HttpClient browser, string? challengeMethod = "S256", string? redirect = null)
    {
        var verifier = Base64UrlTextEncoder.Encode(RandomNumberGenerator.GetBytes(48));
        var nonce = Guid.NewGuid().ToString("N");
        var state = Guid.NewGuid().ToString("N");
        var parameters = new Dictionary<string, string?>
        {
            ["client_id"] = Database.Demo.SpaClientId,
            ["redirect_uri"] = redirect ?? Database.Demo.SpaRedirectUri,
            ["response_type"] = "code",
            ["scope"] = "openid profile roles offline_access events.api",
            ["state"] = state,
            ["nonce"] = nonce,
            ["code_challenge"] = Base64UrlTextEncoder.Encode(SHA256.HashData(Encoding.ASCII.GetBytes(verifier))),
            ["code_challenge_method"] = challengeMethod
        };
        using var response = await browser.GetAsync(QueryHelpers.AddQueryString("connect/authorize", parameters), CancellationToken.None);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var location = response.Headers.Location!;
        var query = QueryHelpers.ParseQuery(location.Query);
        Assert.Equal(state, query["state"].ToString());
        return new AuthorizationCode(query["code"].ToString(), verifier, nonce);
    }

    public async Task<HttpResponseMessage> RedeemAsync(HttpClient browser, AuthorizationCode code, string? verifier = null)
    {
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code",
            ["client_id"] = Database.Demo.SpaClientId,
            ["redirect_uri"] = Database.Demo.SpaRedirectUri,
            ["code"] = code.Code,
            ["code_verifier"] = verifier ?? code.Verifier
        });
        return await browser.PostAsync("connect/token", form, CancellationToken.None);
    }

    public async Task<JsonElement> HumanTokensAsync(HttpClient browser, bool technician = false)
    {
        await LoginAsync(browser, technician ? Database.Demo.TechnicianEmail : Database.Demo.DispatcherEmail,
            technician ? Database.Demo.TechnicianPassword : Database.Demo.DispatcherPassword);
        var code = await CodeAsync(browser);
        using var response = await RedeemAsync(browser, code);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>(CancellationToken.None);
    }

    public async Task<HttpResponseMessage> RefreshAsync(HttpClient browser, string token)
    {
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "refresh_token",
            ["client_id"] = Database.Demo.SpaClientId,
            ["refresh_token"] = token
        });
        return await browser.PostAsync("connect/token", form, CancellationToken.None);
    }

    public async Task DisposeAsync()
    {
        if (Factory is not null) await Factory.DisposeAsync();
        await Database.DisposeAsync();
    }

    private sealed class AuthenticationFactory(SqlAuthenticationFixture owner) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            builder.ConfigureLogging(logging => logging.ClearProviders());
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Backend:SqlConnectionString"] = owner.Database.ConnectionString,
                ["Backend:AllowedOrigins:0"] = "https://client.tests.localhost",
                ["Authentication:Issuer"] = Issuer,
                ["Authentication:SpaClientId"] = owner.Database.Demo.SpaClientId,
                ["Authentication:SpaOrigin"] = "https://client.tests.localhost",
                ["Authentication:LoginPermitLimit"] = "10000",
                ["Database:ApplyMigrationsOnStartup"] = "false",
                ["Demo:Enabled"] = "false"
            }));
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<TimeProvider>();
                services.AddSingleton<TimeProvider>(owner.Clock);
                services.PostConfigure<CookieAuthenticationOptions>(Microsoft.AspNetCore.Identity.IdentityConstants.ApplicationScheme,
                    options => options.TimeProvider = owner.Clock);
            });
        }
    }
}

public sealed record AuthorizationCode(string Code, string Verifier, string Nonce);

public sealed class AuthenticationClock : TimeProvider
{
    private TimeSpan offset;
    public override DateTimeOffset GetUtcNow() => DateTimeOffset.UtcNow + offset;
    public void Reset() => offset = TimeSpan.Zero;
    public void Advance(TimeSpan duration) => offset += duration;
}
