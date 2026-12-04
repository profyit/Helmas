using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FieldEventManagement.Backend.Tests.Integration;
using FieldEventManagement.Contracts;

namespace FieldEventManagement.Backend.Tests;

[Trait("Category", "Integration")]
[Trait("TestType", "Integration")]
public sealed class CarterValidationCompatibilityTests(SqlAuthenticationFixture fixture) : IClassFixture<SqlAuthenticationFixture>
{
    [Theory]
    [InlineData("", 2, "Title")]
    [InlineData("Field alert", 99, "Priority")]
    public async Task ProductionIngestionRouteUsesSharedValidationAndReturnsProblemDetails(string title, int priority, string field)
    {
        using var client = fixture.Browser();
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "client_credentials",
            ["scope"] = "events.ingest",
            ["client_id"] = fixture.Database.Demo.AgentClientId,
            ["client_secret"] = fixture.Database.Demo.AgentClientSecret
        });
        using var tokenResponse = await client.PostAsync("/connect/token", form, CancellationToken.None);
        Assert.Equal(HttpStatusCode.OK, tokenResponse.StatusCode);
        var tokens = await tokenResponse.Content.ReadFromJsonAsync<JsonElement>(CancellationToken.None);
        client.DefaultRequestHeaders.Authorization = new("Bearer", tokens.GetProperty("access_token").GetString());
        var payload = new EventPayload
        {
            SchemaVersion = 1,
            SourceId = fixture.Database.Demo.SourceId,
            ExternalEventId = Guid.NewGuid().ToString(),
            Type = "alarm",
            Title = title,
            Priority = (EventPriority)priority,
            OccurredAtUtc = "2026-11-27T10:00:00.000Z"
        };
        using var response = await client.PostAsJsonAsync("/api/v1/ingestion/events",
            new DeliveryEnvelope(Guid.CreateVersion7(), payload, new string('a', 64)), CancellationToken.None);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(CancellationToken.None));
        Assert.NotEmpty(body.RootElement.GetProperty("errors").GetProperty(field).EnumerateArray());
    }
}
