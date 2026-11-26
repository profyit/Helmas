using System.Net;
using FieldEventManagement.TestSupport;

namespace FieldEventManagement.Backend.Tests.Integration;

[Trait("Category", "Bootstrap")]
public sealed class BootstrapEnvironmentTests
{
    [BootstrapTheory]
    [InlineData("/health/live")]
    [InlineData("/health/ready")]
    public async Task BackendHealthChecksSucceedOverTrustedHttps(string path)
    {
        using var authority = BootstrapEnvironment.LoadAuthority();
        using var handler = BootstrapEnvironment.CreateHandler(authority);
        using var client = new HttpClient(handler, disposeHandler: false) { Timeout = BootstrapEnvironment.RequestTimeout };
        using var response = await client.GetAsync(new Uri(BootstrapEnvironment.Endpoint("FIELD_EVENTS_BACKEND_URL"), path), CancellationToken.None);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [BootstrapTheory]
    [InlineData("/dispatcher/events/deep-link")]
    [InlineData("/ngsw.json")]
    public async Task ClientServesDeepLinksAndTheProductionManifest(string path)
    {
        using var authority = BootstrapEnvironment.LoadAuthority();
        using var handler = BootstrapEnvironment.CreateHandler(authority);
        using var client = new HttpClient(handler, disposeHandler: false) { Timeout = BootstrapEnvironment.RequestTimeout };
        using var response = await client.GetAsync(new Uri(BootstrapEnvironment.Endpoint("FIELD_EVENTS_CLIENT_URL"), path), CancellationToken.None);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [BootstrapFact]
    public async Task CorsAllowsOnlyTheConfiguredClientOrigin()
    {
        using var authority = BootstrapEnvironment.LoadAuthority();
        using var handler = BootstrapEnvironment.CreateHandler(authority);
        using var client = new HttpClient(handler, disposeHandler: false) { Timeout = BootstrapEnvironment.RequestTimeout };
        var endpoint = new Uri(BootstrapEnvironment.Endpoint("FIELD_EVENTS_BACKEND_URL"), "/health/live");
        var clientOrigin = BootstrapEnvironment.Endpoint("FIELD_EVENTS_CLIENT_URL").GetLeftPart(UriPartial.Authority);
        using var allowedRequest = new HttpRequestMessage(HttpMethod.Get, endpoint);
        allowedRequest.Headers.Add("Origin", clientOrigin);
        using var allowedResponse = await client.SendAsync(allowedRequest, CancellationToken.None);
        Assert.Equal(clientOrigin, Assert.Single(allowedResponse.Headers.GetValues("Access-Control-Allow-Origin")));
        using var foreignRequest = new HttpRequestMessage(HttpMethod.Get, endpoint);
        foreignRequest.Headers.Add("Origin", "https://unapproved.invalid");
        using var foreignResponse = await client.SendAsync(foreignRequest, CancellationToken.None);
        Assert.False(foreignResponse.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [BootstrapFact]
    public async Task HttpsRejectsAnUntrustedAuthority()
    {
        using var authority = BootstrapEnvironment.LoadAuthority();
        using var handler = BootstrapEnvironment.CreateHandler(authority, trustAuthority: false);
        using var client = new HttpClient(handler, disposeHandler: false) { Timeout = BootstrapEnvironment.RequestTimeout };
        var exception = await Assert.ThrowsAsync<HttpRequestException>(() =>
            client.GetAsync(new Uri(BootstrapEnvironment.Endpoint("FIELD_EVENTS_BACKEND_URL"), "/health/live"), CancellationToken.None));
        Assert.Equal(HttpRequestError.SecureConnectionError, exception.HttpRequestError);
    }

    [BootstrapFact]
    public async Task HttpsRejectsTheWrongCertificateHostname()
    {
        using var authority = BootstrapEnvironment.LoadAuthority();
        using var handler = BootstrapEnvironment.CreateHandler(authority);
        using var client = new HttpClient(handler, disposeHandler: false) { Timeout = BootstrapEnvironment.RequestTimeout };
        using var request = new HttpRequestMessage(HttpMethod.Get,
            new Uri(BootstrapEnvironment.Endpoint("FIELD_EVENTS_BACKEND_URL"), "/health/live"));
        request.Headers.Host = "wrong-host.invalid";
        var exception = await Assert.ThrowsAsync<HttpRequestException>(() => client.SendAsync(request, CancellationToken.None));
        Assert.Equal(HttpRequestError.SecureConnectionError, exception.HttpRequestError);
    }
}
