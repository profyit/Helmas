using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.IdentityModel.JsonWebTokens;

namespace FieldEventManagement.Backend.Tests;

[Trait("TestType", "Compatibility")]
public sealed class OpenIddictCompatibilityTests(OpenIddictCompatibilityFixture fixture)
    : IClassFixture<OpenIddictCompatibilityFixture>
{
    [Fact]
    public async Task InternalEndpointRoutingPreservesTheSingleCanonicalIssuer()
    {
        using var tokenResponse = await fixture.RequestTokenAsync(endpoint: OpenIddictCompatibilityFixture.InternalOrigin + "connect/token");
        tokenResponse.EnsureSuccessStatusCode();
        using var token = JsonDocument.Parse(await tokenResponse.Content.ReadAsStringAsync(CancellationToken.None));
        var accessToken = token.RootElement.GetProperty("access_token").GetString();
        Assert.NotNull(accessToken);
        Assert.Equal(OpenIddictCompatibilityFixture.Issuer, new JsonWebToken(accessToken).Issuer);
        using var request = new HttpRequestMessage(HttpMethod.Get, OpenIddictCompatibilityFixture.InternalOrigin + "protected");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        using var response = await fixture.Client.SendAsync(request, CancellationToken.None);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task DiscoveryPublishesTheIssuerTokenEndpointAndPublicSigningKey()
    {
        using var discovery = JsonDocument.Parse(await fixture.Client.GetStringAsync(".well-known/openid-configuration", CancellationToken.None));
        Assert.Equal(OpenIddictCompatibilityFixture.Issuer, discovery.RootElement.GetProperty("issuer").GetString());
        Assert.Equal(OpenIddictCompatibilityFixture.Issuer + "connect/token", discovery.RootElement.GetProperty("token_endpoint").GetString());
        var keySetUri = discovery.RootElement.GetProperty("jwks_uri").GetString();
        Assert.Equal(OpenIddictCompatibilityFixture.Issuer + ".well-known/jwks", keySetUri);
        using var keys = JsonDocument.Parse(await fixture.Client.GetStringAsync(keySetUri, CancellationToken.None));
        var signingKey = Assert.Single(keys.RootElement.GetProperty("keys").EnumerateArray());
        Assert.Equal("RSA", signingKey.GetProperty("kty").GetString());
        Assert.False(string.IsNullOrEmpty(signingKey.GetProperty("kid").GetString()));
        Assert.False(signingKey.TryGetProperty("d", out _));
    }

    [Fact]
    public async Task ARealIssuedJwtPassesLocalValidationAndATamperedSignatureIsRejected()
    {
        using var tokenResponse = await fixture.RequestTokenAsync();
        tokenResponse.EnsureSuccessStatusCode();
        using var token = JsonDocument.Parse(await tokenResponse.Content.ReadAsStringAsync(CancellationToken.None));
        Assert.Equal("Bearer", token.RootElement.GetProperty("token_type").GetString());
        Assert.False(token.RootElement.TryGetProperty("refresh_token", out _));
        var accessToken = token.RootElement.GetProperty("access_token").GetString();
        Assert.NotNull(accessToken);
        var segments = accessToken.Split('.');
        Assert.Equal(3, segments.Length);
        using var request = new HttpRequestMessage(HttpMethod.Get, "/protected");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        using var response = await fixture.Client.SendAsync(request, CancellationToken.None);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(CancellationToken.None));
        Assert.Equal(OpenIddictCompatibilityFixture.ClientId, body.RootElement.GetProperty("subject").GetString());

        var signature = segments[2];
        var tamperedToken = $"{segments[0]}.{segments[1]}.{(signature[0] == 'A' ? 'B' : 'A')}{signature[1..]}";
        using var tamperedRequest = new HttpRequestMessage(HttpMethod.Get, "/protected");
        tamperedRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tamperedToken);
        using var tamperedResponse = await fixture.Client.SendAsync(tamperedRequest, CancellationToken.None);
        Assert.Equal(HttpStatusCode.Unauthorized, tamperedResponse.StatusCode);
    }

    [Theory]
    [InlineData(false, OpenIddictCompatibilityFixture.IngestScope, "invalid_client")]
    [InlineData(true, "unregistered-scope", "invalid_scope")]
    public async Task InvalidClientCredentialsAndScopesAreRejected(bool validSecret, string scope, string error)
    {
        using var response = await fixture.RequestTokenAsync(validSecret, scope);
        Assert.False(response.IsSuccessStatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(CancellationToken.None));
        Assert.Equal(error, body.RootElement.GetProperty("error").GetString());
        Assert.False(body.RootElement.TryGetProperty("access_token", out _));
    }

    [Fact]
    public async Task ProtectedEndpointRejectsRequestsWithoutAToken()
    {
        using var response = await fixture.Client.GetAsync("/protected", CancellationToken.None);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
