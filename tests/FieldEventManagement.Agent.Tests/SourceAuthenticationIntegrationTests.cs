using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace FieldEventManagement.Agent.Tests;

[Trait("Category", "Integration")]
[Trait("TestType", "Integration")]
public sealed class SourceAuthenticationIntegrationTests
{
    [Fact]
    public async Task LiveSourceIdentityIsDerivedFromTheKeyAndChunkedBodiesAreBounded()
    {
        var endpoint = Environment.GetEnvironmentVariable("FIELD_EVENTS_AGENT_URL")
            ?? throw new InvalidOperationException("Set FIELD_EVENTS_AGENT_URL for source integration checks.");
        var key = Environment.GetEnvironmentVariable("DEMO_SOURCE_API_KEY")
            ?? throw new InvalidOperationException("Set DEMO_SOURCE_API_KEY only in the source caller/test environment.");
        var source = Environment.GetEnvironmentVariable("DEMO_SOURCE_ID")
            ?? throw new InvalidOperationException("Set DEMO_SOURCE_ID in the test environment.");
        using var client = new HttpClient { BaseAddress = new Uri(endpoint) };
        client.DefaultRequestHeaders.Add("X-Api-Key", key);
        using var accepted = await client.PostAsJsonAsync("/api/v1/source/auth", new { sourceId = "unrelated-source" }, CancellationToken.None);
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        var identity = await accepted.Content.ReadFromJsonAsync<JsonElement>(CancellationToken.None);
        Assert.Equal(source, identity.GetProperty("sourceId").GetString());
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/source/auth")
        { Content = new StringContent(new string('x', 32769)), Version = HttpVersion.Version11 };
        request.Headers.TransferEncodingChunked = true;
        using var rejected = await client.SendAsync(request, CancellationToken.None);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, rejected.StatusCode);
    }
}
