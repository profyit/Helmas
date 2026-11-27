using System.Net;
using System.Text.Json;

namespace FieldEventManagement.Backend.Tests.Integration;

[Trait("Category", "Integration")]
public sealed class DeploymentTests(DeploymentFixture fixture) : IClassFixture<DeploymentFixture>
{
    [Theory]
    [InlineData("/health/live")]
    [InlineData("/health/ready")]
    public async Task BackendHealthChecksSucceedOverTrustedHttps(string path)
    {
        using var response = await fixture.Client.GetAsync(new Uri(fixture.BackendUrl, path), CancellationToken.None);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData("/health/live", HttpStatusCode.OK)]
    [InlineData("/health/ready", HttpStatusCode.ServiceUnavailable)]
    public async Task AgentReportsLivenessSeparatelyFromDurableIngestionReadiness(string path, HttpStatusCode expected)
    {
        using var response = await fixture.Client.GetAsync(new Uri(fixture.AgentUrl, path), CancellationToken.None);
        Assert.Equal(expected, response.StatusCode);
    }

    [Theory]
    [InlineData("/dispatcher/events/deep-link")]
    [InlineData("/ngsw.json")]
    public async Task ClientServesDeepLinksAndTheProductionManifest(string path)
    {
        using var response = await fixture.Client.GetAsync(new Uri(fixture.ClientUrl, path), CancellationToken.None);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var content = await response.Content.ReadAsStringAsync(CancellationToken.None);
        if (path == "/ngsw.json")
        {
            using var manifest = JsonDocument.Parse(content);
            Assert.NotEmpty(manifest.RootElement.GetProperty("hashTable").EnumerateObject());
        }
        else
        {
            Assert.Contains("<app-root", content);
        }
    }

    [Fact]
    public async Task AgentSeparatesBackendReachabilityFromUninitializedIngestion()
    {
        using var response = await fixture.Client.GetAsync(new Uri(fixture.AgentUrl, "/health/diagnostics"), CancellationToken.None);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(CancellationToken.None));
        var checks = body.RootElement.GetProperty("checks");
        Assert.Equal("Healthy", checks.GetProperty("backend").GetProperty("status").GetString());
        Assert.False(checks.GetProperty("durable-ingestion").GetProperty("data").GetProperty("initialized").GetBoolean());
        Assert.True(checks.GetProperty("durable-ingestion").GetProperty("data").GetProperty("storeInitialized").GetBoolean());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CorsPreflightAllowsOnlyTheConfiguredOrigin(bool allowed)
    {
        var origin = allowed ? fixture.ClientUrl.GetLeftPart(UriPartial.Authority) : "https://unapproved.invalid";
        using var request = new HttpRequestMessage(HttpMethod.Options, new Uri(fixture.BackendUrl, "/health/live"));
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "GET");
        request.Headers.Add("Access-Control-Request-Headers", "Authorization");
        using var response = await fixture.Client.SendAsync(request, CancellationToken.None);
        Assert.Equal(allowed, response.Headers.Contains("Access-Control-Allow-Origin"));
        if (allowed) Assert.Equal(origin, Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin")));
    }

    [Fact]
    public async Task CorsAllowsOnlyTheConfiguredClientOrigin()
    {
        var endpoint = new Uri(fixture.BackendUrl, "/health/live");
        var clientOrigin = fixture.ClientUrl.GetLeftPart(UriPartial.Authority);
        using var allowedRequest = new HttpRequestMessage(HttpMethod.Get, endpoint);
        allowedRequest.Headers.Add("Origin", clientOrigin);
        using var allowedResponse = await fixture.Client.SendAsync(allowedRequest, CancellationToken.None);
        Assert.Equal(clientOrigin, Assert.Single(allowedResponse.Headers.GetValues("Access-Control-Allow-Origin")));
        using var foreignRequest = new HttpRequestMessage(HttpMethod.Get, endpoint);
        foreignRequest.Headers.Add("Origin", "https://unapproved.invalid");
        using var foreignResponse = await fixture.Client.SendAsync(foreignRequest, CancellationToken.None);
        Assert.False(foreignResponse.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task HttpsRejectsAnUntrustedAuthority()
    {
        var exception = await Assert.ThrowsAsync<HttpRequestException>(() =>
            fixture.UntrustedClient.GetAsync(new Uri(fixture.BackendUrl, "/health/live"), CancellationToken.None));
        Assert.Equal(HttpRequestError.SecureConnectionError, exception.HttpRequestError);
    }

    [Fact]
    public async Task HttpsRejectsTheWrongCertificateHostname()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(fixture.BackendUrl, "/health/live"));
        request.Headers.Host = "wrong-host.invalid";
        var exception = await Assert.ThrowsAsync<HttpRequestException>(() => fixture.Client.SendAsync(request, CancellationToken.None));
        Assert.Equal(HttpRequestError.SecureConnectionError, exception.HttpRequestError);
    }
}
