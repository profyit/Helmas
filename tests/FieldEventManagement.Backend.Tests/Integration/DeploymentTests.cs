using System.Net;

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
