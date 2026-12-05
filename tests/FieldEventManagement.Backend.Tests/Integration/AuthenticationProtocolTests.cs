using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using FieldEventManagement.Backend.Domain.Events;
using FieldEventManagement.Backend.Persistence;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using OpenIddict.Server;

namespace FieldEventManagement.Backend.Tests.Integration;

[Trait("Category", "Integration")]
[Trait("TestType", "Integration")]
public sealed class AuthenticationProtocolTests : IClassFixture<SqlAuthenticationFixture>
{
    private readonly SqlAuthenticationFixture fixture;
    public AuthenticationProtocolTests(SqlAuthenticationFixture fixture)
    {
        this.fixture = fixture;
        fixture.Clock.Reset();
    }

    [Theory]
    [InlineData("email-empty")]
    [InlineData("email-long")]
    [InlineData("email-format")]
    [InlineData("password-empty")]
    [InlineData("password-long")]
    [InlineData("unknown-user")]
    public async Task LoginRejectsEachInvalidCredentialBoundaryWithoutIssuingACookie(string fault)
    {
        using var browser = fixture.Browser();
        var csrf = await SqlAuthenticationFixture.CsrfAsync(browser);
        var email = fault switch
        {
            "email-empty" => " ",
            "email-long" => new string('x', 257) + "@tests.localhost",
            "email-format" => "invalid-address",
            "unknown-user" => $"absent-{Guid.NewGuid():N}@tests.localhost",
            _ => fixture.Database.Demo.DispatcherEmail
        };
        var password = fault == "password-empty" ? "" : fault == "password-long" ? new string('x', 1025) : "invalid-password";
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/account/login")
        { Content = JsonContent.Create(new { email, password }) };
        request.Headers.Add("X-CSRF-TOKEN", csrf);
        using var response = await browser.SendAsync(request, CancellationToken.None);
        Assert.Equal(fault == "unknown-user" ? HttpStatusCode.Unauthorized : HttpStatusCode.BadRequest, response.StatusCode);
        Assert.False(response.Headers.TryGetValues("Set-Cookie", out var cookies) && cookies.Any(cookie => cookie.StartsWith("__Host-FieldEvents.Login=", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task SigningInAgainRevokesThePreviousCookieSession()
    {
        using var browser = fixture.Browser();
        var previous = await fixture.HumanTokensAsync(browser);
        await SqlAuthenticationFixture.LoginAsync(browser, fixture.Database.Demo.DispatcherEmail, fixture.Database.Demo.DispatcherPassword);
        using var invalidated = await GetAsync(browser, "/api/v1/auth/session", previous);
        Assert.NotEqual(HttpStatusCode.OK, invalidated.StatusCode);
        var code = await fixture.CodeAsync(browser);
        using var redeemed = await fixture.RedeemAsync(browser, code);
        Assert.Equal(HttpStatusCode.OK, redeemed.StatusCode);
        var renewed = await redeemed.Content.ReadFromJsonAsync<JsonElement>(CancellationToken.None);
        using var eligible = await GetAsync(browser, "/api/v1/auth/session", renewed);
        Assert.Equal(HttpStatusCode.OK, eligible.StatusCode);
    }

    [Fact]
    public async Task RealCodePkceLoginIssuesAudienceBoundJwtAndEligibleSession()
    {
        using var browser = fixture.Browser();
        var tokens = await fixture.HumanTokensAsync(browser);
        var jwt = new JsonWebToken(tokens.GetProperty("access_token").GetString());
        Assert.Equal(SqlAuthenticationFixture.Issuer, jwt.Issuer);
        Assert.Contains("field-events-api", jwt.Audiences);
        Assert.Equal("Dispatcher", jwt.GetClaim("role").Value);
        Assert.False(string.IsNullOrEmpty(tokens.GetProperty("refresh_token").GetString()));
        using var response = await GetAsync(browser, "api/v1/auth/session", tokens);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var session = await response.Content.ReadFromJsonAsync<JsonElement>(CancellationToken.None);
        Assert.Equal(jwt.GetClaim("sid").Value, session.GetProperty("sessionId").GetString());
        using var role = await GetAsync(browser, "api/v1/auth/probes/dispatcher", tokens);
        Assert.Equal(HttpStatusCode.NoContent, role.StatusCode);
        using var forbidden = await GetAsync(browser, "api/v1/auth/probes/technician", tokens);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        using var cookieOnly = await browser.GetAsync("api/v1/auth/session", CancellationToken.None);
        Assert.Equal(HttpStatusCode.Unauthorized, cookieOnly.StatusCode);
    }

    [Fact]
    public async Task RefreshRotatesAndReplayRevokesTheAuthorizationChain()
    {
        using var browser = fixture.Browser();
        var original = await fixture.HumanTokensAsync(browser);
        var oldRefresh = original.GetProperty("refresh_token").GetString()!;
        using var renewed = await fixture.RefreshAsync(browser, oldRefresh);
        Assert.Equal(HttpStatusCode.OK, renewed.StatusCode);
        var next = await renewed.Content.ReadFromJsonAsync<JsonElement>(CancellationToken.None);
        Assert.False(string.Equals(oldRefresh, next.GetProperty("refresh_token").GetString(), StringComparison.Ordinal));
        Assert.Equal(new JsonWebToken(original.GetProperty("access_token").GetString()).GetClaim("sid").Value,
            new JsonWebToken(next.GetProperty("access_token").GetString()).GetClaim("sid").Value);
        using var replay = await fixture.RefreshAsync(browser, oldRefresh);
        Assert.Equal(HttpStatusCode.BadRequest, replay.StatusCode);
        using var afterReplay = await fixture.RefreshAsync(browser, next.GetProperty("refresh_token").GetString()!);
        Assert.Equal(HttpStatusCode.BadRequest, afterReplay.StatusCode);
        using var access = await GetAsync(browser, "api/v1/auth/session", next);
        Assert.NotEqual(HttpStatusCode.OK, access.StatusCode);
    }

    [Fact]
    public async Task ConcurrentRefreshRedemptionsCannotCreateTwoValidChains()
    {
        for (var attempt = 0; attempt < 10; attempt++)
        {
            using var browser = fixture.Browser();
            var original = await fixture.HumanTokensAsync(browser);
            var token = original.GetProperty("refresh_token").GetString()!;
            var responses = await Task.WhenAll(fixture.RefreshAsync(browser, token), fixture.RefreshAsync(browser, token));
            try
            {
                Assert.True(responses.Count(response => response.StatusCode == HttpStatusCode.OK) <= 1);
                Assert.Contains(responses, response => response.StatusCode == HttpStatusCode.BadRequest);
            }
            finally { foreach (var response in responses) response.Dispose(); }
        }
    }

    [Theory]
    [InlineData("incorrect-verifier")]
    [InlineData("")]
    public async Task TokenEndpointRejectsWrongOrMissingPkceVerifier(string verifier)
    {
        using var browser = fixture.Browser();
        await SqlAuthenticationFixture.LoginAsync(browser, fixture.Database.Demo.DispatcherEmail, fixture.Database.Demo.DispatcherPassword);
        var code = await fixture.CodeAsync(browser);
        using var response = await fixture.RedeemAsync(browser, code, verifier);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task AuthorizationCodeIsSingleUse()
    {
        using var browser = fixture.Browser();
        await SqlAuthenticationFixture.LoginAsync(browser, fixture.Database.Demo.DispatcherEmail, fixture.Database.Demo.DispatcherPassword);
        var code = await fixture.CodeAsync(browser);
        using var first = await fixture.RedeemAsync(browser, code);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        using var replay = await fixture.RedeemAsync(browser, code);
        Assert.Equal(HttpStatusCode.BadRequest, replay.StatusCode);
    }

    [Fact]
    public async Task LoginRequiresCsrfAndUsesAngularInsteadOfServerPages()
    {
        using var browser = fixture.Browser();
        using var missingCsrf = await browser.PostAsJsonAsync("api/v1/account/login",
            new { email = fixture.Database.Demo.DispatcherEmail, password = fixture.Database.Demo.DispatcherPassword }, CancellationToken.None);
        Assert.Equal(HttpStatusCode.BadRequest, missingCsrf.StatusCode);
        using var csrf = await browser.GetAsync("api/v1/account/antiforgery", CancellationToken.None);
        Assert.Contains("no-store", csrf.Headers.CacheControl!.ToString());
        Assert.Contains(csrf.Headers.GetValues("Set-Cookie"), cookie => cookie.Contains("httponly", StringComparison.OrdinalIgnoreCase));
        using var authorize = await browser.GetAsync(QueryHelpers.AddQueryString("connect/authorize", new Dictionary<string, string?>
        {
            ["client_id"] = fixture.Database.Demo.SpaClientId,
            ["response_type"] = "code",
            ["redirect_uri"] = fixture.Database.Demo.SpaRedirectUri,
            ["scope"] = "openid events.api",
            ["code_challenge"] = new string('a', 43),
            ["code_challenge_method"] = "S256"
        }), CancellationToken.None);
        Assert.Equal(HttpStatusCode.Redirect, authorize.StatusCode);
        Assert.Equal("https://client.tests.localhost/sign-in", authorize.Headers.Location!.GetLeftPart(UriPartial.Path));
        using var razor = await browser.GetAsync("Account/Login", CancellationToken.None);
        Assert.Equal(HttpStatusCode.NotFound, razor.StatusCode);
    }

    [Fact]
    public async Task AbsoluteSessionExpiryCannotBeResetByRefreshOrSilentAuthorization()
    {
        using var browser = fixture.Browser();
        var original = await fixture.HumanTokensAsync(browser);
        fixture.Clock.Advance(TimeSpan.FromDays(6));
        using var refreshed = await fixture.RefreshAsync(browser, original.GetProperty("refresh_token").GetString()!);
        Assert.Equal(HttpStatusCode.OK, refreshed.StatusCode);
        var next = await refreshed.Content.ReadFromJsonAsync<JsonElement>(CancellationToken.None);
        var ssoCode = await fixture.CodeAsync(browser);
        using var silentAuthorization = await fixture.RedeemAsync(browser, ssoCode);
        Assert.Equal(HttpStatusCode.OK, silentAuthorization.StatusCode);
        var ssoTokens = await silentAuthorization.Content.ReadFromJsonAsync<JsonElement>(CancellationToken.None);
        Assert.Equal(new JsonWebToken(original.GetProperty("access_token").GetString()).GetClaim("sid").Value,
            new JsonWebToken(ssoTokens.GetProperty("access_token").GetString()).GetClaim("sid").Value);
        fixture.Clock.Advance(TimeSpan.FromDays(2));
        using var expired = await fixture.RefreshAsync(browser, next.GetProperty("refresh_token").GetString()!);
        Assert.Equal(HttpStatusCode.BadRequest, expired.StatusCode);
        using var session = await GetAsync(browser, "api/v1/auth/session", next);
        Assert.NotEqual(HttpStatusCode.OK, session.StatusCode);
    }

    [Fact]
    public async Task LogoutRevokesOnlyTheCurrentSessionAndRequiresCsrf()
    {
        using var browser = fixture.Browser();
        using var other = fixture.Browser();
        var first = await fixture.HumanTokensAsync(browser);
        var second = await fixture.HumanTokensAsync(other);
        var firstJwt = new JsonWebToken(first.GetProperty("access_token").GetString());
        var sessionId = firstJwt.GetClaim("sid").Value;
        await using var bindingDatabase = fixture.Database.CreateContext();
        var subscription = new FieldEventManagement.Backend.Persistence.Entities.PushSubscription
        {
            UserId = firstJwt.Subject,
            DeviceId = "test-browser",
            Endpoint = "https://push.tests.localhost/binding",
            EndpointHash = Guid.NewGuid().ToString("N").PadRight(64, 'a'),
            P256dh = "test-key",
            Auth = "test-auth",
            CreatedAtUtc = DateTimeOffset.UtcNow,
            UpdatedAtUtc = DateTimeOffset.UtcNow
        };
        bindingDatabase.PushSubscriptions.Add(subscription);
        bindingDatabase.PushSessionBindings.Add(new FieldEventManagement.Backend.Persistence.Entities.PushSessionBinding
        { SubscriptionId = subscription.Id, UserId = firstJwt.Subject, SessionId = sessionId, CreatedAtUtc = DateTimeOffset.UtcNow });
        await bindingDatabase.SaveChangesAsync(CancellationToken.None);
        var parameters = new Dictionary<string, string>
        {
            ["client_id"] = fixture.Database.Demo.SpaClientId,
            ["id_token_hint"] = first.GetProperty("id_token").GetString()!,
            ["post_logout_redirect_uri"] = fixture.Database.Demo.SpaPostLogoutRedirectUri
        };
        using (var form = new FormUrlEncodedContent(parameters))
        using (var rejected = await browser.PostAsync("connect/logout", form, CancellationToken.None))
            Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
        parameters["__RequestVerificationToken"] = await SqlAuthenticationFixture.CsrfAsync(browser);
        using (var form = new FormUrlEncodedContent(parameters))
        using (var response = await browser.PostAsync("connect/logout", form, CancellationToken.None))
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        using var revoked = await GetAsync(browser, "api/v1/auth/session", first);
        Assert.NotEqual(HttpStatusCode.OK, revoked.StatusCode);
        using var remaining = await GetAsync(other, "api/v1/auth/session", second);
        Assert.Equal(HttpStatusCode.OK, remaining.StatusCode);
        bindingDatabase.ChangeTracker.Clear();
        Assert.NotNull((await bindingDatabase.PushSessionBindings.SingleAsync(binding => binding.SessionId == sessionId, CancellationToken.None)).RevokedAtUtc);
    }

    [Fact]
    public async Task TechnicianOwnershipProbeRejectsUnrelatedAndFormerAssignments()
    {
        using var browser = fixture.Browser();
        var tokens = await fixture.HumanTokensAsync(browser, technician: true);
        using var role = await GetAsync(browser, "api/v1/auth/probes/technician", tokens);
        Assert.Equal(HttpStatusCode.NoContent, role.StatusCode);
        await using var database = fixture.Database.CreateContext();
        var user = await database.Users.SingleAsync(value => value.Email == fixture.Database.Demo.TechnicianEmail, CancellationToken.None);
        var other = await database.Users.SingleAsync(value => value.Email == fixture.Database.Demo.SecondTechnicianEmail, CancellationToken.None);
        var value = FieldEvent.Create(new EventOrigin(Guid.NewGuid(), fixture.Database.Demo.SourceId, Guid.NewGuid().ToString("N"), new string('a', 64), "agent"),
            new EventDetails("type", "title", null, null, null, null, EventPriority.Normal,
                DateTimeOffset.FromUnixTimeMilliseconds(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds())), TimeProvider.System);
        value.Assign(new(new EventActor("dispatcher", ActorRole.Dispatcher, true), TimeProvider.System), user.Id, true);
        database.Events.Add(value); await database.SaveChangesAsync(CancellationToken.None);
        using var own = await GetAsync(browser, $"api/v1/auth/probes/events/{value.Id}", tokens);
        Assert.Equal(HttpStatusCode.NoContent, own.StatusCode);
        value.Reassign(new(new EventActor("dispatcher", ActorRole.Dispatcher, true), TimeProvider.System), other.Id, true);
        await database.SaveChangesAsync(CancellationToken.None);
        using var removed = await GetAsync(browser, $"api/v1/auth/probes/events/{value.Id}", tokens);
        Assert.Equal(HttpStatusCode.NotFound, removed.StatusCode);
    }

    [Theory]
    [InlineData("issuer")]
    [InlineData("audience")]
    [InlineData("signature")]
    [InlineData("unsigned")]
    [InlineData("expired")]
    public async Task ApiRejectsInvalidJwtSecurityProperties(string fault)
    {
        using var browser = fixture.Browser();
        var tokens = await fixture.HumanTokensAsync(browser);
        var original = tokens.GetProperty("access_token").GetString()!;
        var parts = original.Split('.');
        var payload = JsonNode.Parse(Base64UrlTextEncoder.Decode(parts[1]))!;
        var header = JsonNode.Parse(Base64UrlTextEncoder.Decode(parts[0]))!;
        string invalid;
        if (fault == "expired")
        {
            fixture.Clock.Advance(TimeSpan.FromMinutes(16));
            invalid = original;
        }
        else if (fault == "signature")
        {
            payload["name"] = "tampered";
            invalid = parts[0] + "." + Base64UrlTextEncoder.Encode(System.Text.Encoding.UTF8.GetBytes(payload.ToJsonString())) + "." + parts[2];
        }
        else if (fault == "unsigned")
        {
            header["alg"] = "none";
            invalid = Base64UrlTextEncoder.Encode(System.Text.Encoding.UTF8.GetBytes(header.ToJsonString())) + "." + parts[1] + ".";
        }
        else
        {
            payload[fault == "issuer" ? "iss" : "aud"] = "https://unapproved.tests.localhost/";
            var signing = fixture.Factory.Services.GetRequiredService<IOptionsMonitor<OpenIddictServerOptions>>().CurrentValue.SigningCredentials[0];
            invalid = new JsonWebTokenHandler().CreateToken(payload.ToJsonString(), signing,
                new Dictionary<string, object> { ["typ"] = header["typ"]!.GetValue<string>() });
        }
        using var request = new HttpRequestMessage(HttpMethod.Get, "api/v1/auth/session");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", invalid);
        using var response = await browser.SendAsync(request, CancellationToken.None);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task MachineClientHasNoHumanRolesOrRefreshTokenAndHonorsSourceGrants()
    {
        using var browser = fixture.Browser();
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "client_credentials",
            ["client_id"] = fixture.Database.Demo.AgentClientId,
            ["client_secret"] = fixture.Database.Demo.AgentClientSecret,
            ["scope"] = "events.ingest"
        });
        using var issued = await browser.PostAsync("connect/token", form, CancellationToken.None);
        Assert.Equal(HttpStatusCode.OK, issued.StatusCode);
        var tokens = await issued.Content.ReadFromJsonAsync<JsonElement>(CancellationToken.None);
        using var machine = await GetAsync(browser, "api/v1/auth/probes/machine", tokens);
        Assert.Equal(HttpStatusCode.NoContent, machine.StatusCode);
        Assert.False(tokens.TryGetProperty("refresh_token", out _));
        var jwt = new JsonWebToken(tokens.GetProperty("access_token").GetString());
        Assert.DoesNotContain(jwt.Claims, claim => claim.Type == "role");
        using var human = await GetAsync(browser, "api/v1/auth/session", tokens);
        Assert.Equal(HttpStatusCode.Forbidden, human.StatusCode);
        using var allowed = await GetAsync(browser, "api/v1/auth/probes/sources/source", tokens);
        Assert.Equal(HttpStatusCode.NoContent, allowed.StatusCode);
        using var unrelated = await GetAsync(browser, "api/v1/auth/probes/sources/unrelated", tokens);
        Assert.Equal(HttpStatusCode.Forbidden, unrelated.StatusCode);
        await using var database = fixture.Database.CreateContext();
        var grant = await database.AgentSourceGrants.SingleAsync(CancellationToken.None);
        grant.IsEnabled = false;
        await database.SaveChangesAsync(CancellationToken.None);
        try
        {
            using var disabled = await GetAsync(browser, "api/v1/auth/probes/sources/source", tokens);
            Assert.Equal(HttpStatusCode.Forbidden, disabled.StatusCode);
        }
        finally { grant.IsEnabled = true; await database.SaveChangesAsync(CancellationToken.None); }
    }

    [Fact]
    public async Task SilentAuthorizationWithoutLoginReturnsProtocolErrorAndPreservesState()
    {
        using var browser = fixture.Browser();
        var state = Guid.NewGuid().ToString("N");
        using var response = await browser.GetAsync(QueryHelpers.AddQueryString("connect/authorize", new Dictionary<string, string?>
        {
            ["client_id"] = fixture.Database.Demo.SpaClientId,
            ["response_type"] = "code",
            ["redirect_uri"] = fixture.Database.Demo.SpaRedirectUri,
            ["scope"] = "openid events.api",
            ["code_challenge"] = new string('a', 43),
            ["code_challenge_method"] = "S256",
            ["prompt"] = "none",
            ["state"] = state
        }), CancellationToken.None);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(new Uri(fixture.Database.Demo.SpaRedirectUri).GetLeftPart(UriPartial.Path), response.Headers.Location!.GetLeftPart(UriPartial.Path));
        var query = QueryHelpers.ParseQuery(response.Headers.Location.Query);
        Assert.Equal("login_required", query["error"].ToString());
        Assert.Equal(state, query["state"].ToString());
        Assert.False(query.ContainsKey("code"));
    }

    [Theory]
    [InlineData("https://unapproved.tests.localhost/callback", "S256")]
    [InlineData(null, "plain")]
    [InlineData(null, null)]
    public async Task AuthorizationRejectsUnregisteredRedirectAndNonS256Pkce(string? redirect, string? method)
    {
        using var browser = fixture.Browser();
        using var response = await browser.GetAsync(QueryHelpers.AddQueryString("connect/authorize", new Dictionary<string, string?>
        {
            ["client_id"] = fixture.Database.Demo.SpaClientId,
            ["response_type"] = "code",
            ["redirect_uri"] = redirect ?? fixture.Database.Demo.SpaRedirectUri,
            ["scope"] = "openid events.api",
            ["code_challenge"] = method is null ? null : new string('a', 43),
            ["code_challenge_method"] = method
        }), CancellationToken.None);
        if (response.StatusCode == HttpStatusCode.Redirect)
        {
            Assert.Equal(new Uri(fixture.Database.Demo.SpaRedirectUri).GetLeftPart(UriPartial.Path), response.Headers.Location!.GetLeftPart(UriPartial.Path));
            Assert.True(QueryHelpers.ParseQuery(response.Headers.Location.Query).ContainsKey("error"));
        }
        else Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task NewServerInstancePreservesSigningEncryptionCookieAndSessionKeys()
    {
        using var browser = fixture.Browser();
        var cookie = await SqlAuthenticationFixture.LoginAsync(browser, fixture.Database.Demo.DispatcherEmail, fixture.Database.Demo.DispatcherPassword);
        var code = await fixture.CodeAsync(browser);
        using var issued = await fixture.RedeemAsync(browser, code);
        var original = await issued.Content.ReadFromJsonAsync<JsonElement>(CancellationToken.None);
        await using var next = fixture.NewInstance();
        using var restarted = next.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        { BaseAddress = new Uri(SqlAuthenticationFixture.Issuer), AllowAutoRedirect = false });
        restarted.DefaultRequestHeaders.Add("Cookie", cookie);
        using var access = await GetAsync(restarted, "api/v1/auth/session", original);
        Assert.Equal(HttpStatusCode.OK, access.StatusCode);
        using var refresh = await fixture.RefreshAsync(restarted, original.GetProperty("refresh_token").GetString()!);
        Assert.Equal(HttpStatusCode.OK, refresh.StatusCode);
        var sso = await fixture.CodeAsync(restarted);
        Assert.False(string.IsNullOrWhiteSpace(sso.Code));
    }

    [Fact]
    public async Task DisabledUserCannotLoginOrUseAnExistingAccessToken()
    {
        using var browser = fixture.Browser();
        var tokens = await fixture.HumanTokensAsync(browser, technician: true);
        await using var database = fixture.Database.CreateContext();
        var user = await database.Users.SingleAsync(value => value.Email == fixture.Database.Demo.TechnicianEmail, CancellationToken.None);
        user.IsEnabled = false;
        await database.SaveChangesAsync(CancellationToken.None);
        try
        {
            using var session = await GetAsync(browser, "api/v1/auth/session", tokens);
            Assert.Equal(HttpStatusCode.Forbidden, session.StatusCode);
            var csrf = await SqlAuthenticationFixture.CsrfAsync(browser);
            using var login = new HttpRequestMessage(HttpMethod.Post, "api/v1/account/login")
            { Content = JsonContent.Create(new { email = fixture.Database.Demo.TechnicianEmail, password = fixture.Database.Demo.TechnicianPassword }) };
            login.Headers.Add("X-CSRF-TOKEN", csrf);
            using var denied = await browser.SendAsync(login, CancellationToken.None);
            Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
        }
        finally { user.IsEnabled = true; await database.SaveChangesAsync(CancellationToken.None); }
    }

    [Fact]
    public async Task IdentityLocksOutRepeatedPasswordFailures()
    {
        using var browser = fixture.Browser();
        var csrf = await SqlAuthenticationFixture.CsrfAsync(browser);
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<Microsoft.AspNetCore.Identity.UserManager<Backend.Persistence.Entities.AppUser>>();
        var user = (await users.FindByEmailAsync(fixture.Database.Demo.SecondTechnicianEmail))!;
        try
        {
            for (var attempt = 0; attempt < 5; attempt++)
            {
                using var request = new HttpRequestMessage(HttpMethod.Post, "api/v1/account/login")
                { Content = JsonContent.Create(new { email = fixture.Database.Demo.SecondTechnicianEmail, password = "incorrect-password" }) };
                request.Headers.Add("X-CSRF-TOKEN", csrf);
                using var response = await browser.SendAsync(request, CancellationToken.None);
                Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            }
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().Entry(user).ReloadAsync(CancellationToken.None);
            Assert.True(await users.IsLockedOutAsync(user));
        }
        finally
        {
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().Entry(user).ReloadAsync(CancellationToken.None);
            Assert.True((await users.SetLockoutEndDateAsync(user, null)).Succeeded);
            Assert.True((await users.ResetAccessFailedCountAsync(user)).Succeeded);
        }
    }

    private static async Task<HttpResponseMessage> GetAsync(HttpClient browser, string path, JsonElement tokens)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tokens.GetProperty("access_token").GetString());
        return await browser.SendAsync(request, CancellationToken.None);
    }
}
