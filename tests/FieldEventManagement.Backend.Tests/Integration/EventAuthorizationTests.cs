using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using FieldEventManagement.Backend.Domain.Events;
using FieldEventManagement.Backend.Features.Events;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace FieldEventManagement.Backend.Tests.Integration;

[Trait("Category", "Integration")]
[Trait("TestType", "Integration")]
public sealed class EventAuthorizationTests(SqlAuthenticationFixture fixture) : IClassFixture<SqlAuthenticationFixture>
{
    [Fact]
    public async Task EstablishedHubConnectionClosesWhenItsRealAccessTokenExpires()
    {
        await using var factory = fixture.Factory.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Authentication:AccessTokenLifetime"] = "00:00:10",
                ["Authentication:AuthorizationCodeLifetime"] = "00:00:05"
            })));
        using var client = factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        { BaseAddress = new Uri(SqlAuthenticationFixture.Issuer), AllowAutoRedirect = false });
        var tokens = await fixture.HumanTokensAsync(client);
        var token = tokens.GetProperty("access_token").GetString()!;
        client.DefaultRequestHeaders.Authorization = new("Bearer", token);
        using var negotiated = await client.PostAsync("/hubs/events/negotiate?negotiateVersion=1", null, CancellationToken.None);
        Assert.Equal(HttpStatusCode.OK, negotiated.StatusCode);
        var negotiation = await negotiated.Content.ReadFromJsonAsync<JsonElement>(CancellationToken.None);
        var sockets = factory.Server.CreateWebSocketClient();
        sockets.ConfigureRequest = request =>
        {
            request.Headers.Authorization = "Bearer " + token;
            request.Headers.Origin = "https://client.tests.localhost";
        };
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(35));
        using var socket = await sockets.ConnectAsync(new Uri("wss://localhost:5001/hubs/events?id="
            + Uri.EscapeDataString(negotiation.GetProperty("connectionToken").GetString()!)), deadline.Token);
        var handshake = Encoding.UTF8.GetBytes("{\"protocol\":\"json\",\"version\":1}\u001e");
        await socket.SendAsync(new ArraySegment<byte>(handshake), WebSocketMessageType.Text, true, deadline.Token);
        var buffer = new byte[4096];
        var response = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), deadline.Token);
        Assert.Contains("{}", Encoding.UTF8.GetString(buffer, 0, response.Count));
        do { response = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), deadline.Token); }
        while (response.MessageType != WebSocketMessageType.Close);
        Assert.True(socket.State is WebSocketState.CloseReceived or WebSocketState.Closed);
    }

    [Fact]
    public async Task MachineIngestionUsesTheSameCommitReceiptAndCannotReadHumanDataOrJoinTheHub()
    {
        using var machine = fixture.Browser();
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "client_credentials",
            ["scope"] = "events.ingest",
            ["client_id"] = fixture.Database.Demo.AgentClientId,
            ["client_secret"] = fixture.Database.Demo.AgentClientSecret
        });
        using var tokensResponse = await machine.PostAsync("/connect/token", form, CancellationToken.None);
        Assert.Equal(HttpStatusCode.OK, tokensResponse.StatusCode);
        var tokens = await tokensResponse.Content.ReadFromJsonAsync<JsonElement>(CancellationToken.None);
        machine.DefaultRequestHeaders.Authorization = new("Bearer", tokens.GetProperty("access_token").GetString());
        var payload = new FieldEventManagement.Contracts.EventPayload
        {
            SchemaVersion = 1,
            SourceId = fixture.Database.Demo.SourceId,
            ExternalEventId = Guid.NewGuid().ToString(),
            Type = "protocol-test",
            Title = "Machine event",
            Priority = FieldEventManagement.Contracts.EventPriority.Normal,
            OccurredAtUtc = "2026-11-27T10:00:00Z"
        };
        var envelope = new FieldEventManagement.Contracts.DeliveryEnvelope(Guid.CreateVersion7(), payload,
            FieldEventManagement.Contracts.CanonicalPayload.Hash(FieldEventManagement.Contracts.CanonicalPayload.Serialize(payload)));
        using var created = await machine.PostAsJsonAsync("/api/v1/ingestion/events", envelope, CancellationToken.None);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var receipt = await created.Content.ReadFromJsonAsync<FieldEventManagement.Contracts.BackendReceipt>(CancellationToken.None);
        using var repeated = await machine.PostAsJsonAsync("/api/v1/ingestion/events", envelope, CancellationToken.None);
        Assert.Equal(HttpStatusCode.OK, repeated.StatusCode);
        var duplicate = await repeated.Content.ReadFromJsonAsync<FieldEventManagement.Contracts.BackendReceipt>(CancellationToken.None);
        Assert.Equal(receipt!.EventId, duplicate!.EventId);
        Assert.Equal(receipt.PersistedAtUtc, duplicate.PersistedAtUtc);
        var changedPayload = payload with { Title = "Conflicting report" };
        using var conflict = await machine.PostAsJsonAsync("/api/v1/ingestion/events", envelope with
        {
            Payload = changedPayload,
            PayloadHash = FieldEventManagement.Contracts.CanonicalPayload.Hash(FieldEventManagement.Contracts.CanonicalPayload.Serialize(changedPayload))
        }, CancellationToken.None);
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        var ungrantedPayload = payload with { SourceId = "ungranted-source", ExternalEventId = Guid.NewGuid().ToString() };
        using var ungranted = await machine.PostAsJsonAsync("/api/v1/ingestion/events", envelope with
        {
            MessageId = Guid.CreateVersion7(),
            Payload = ungrantedPayload,
            PayloadHash = FieldEventManagement.Contracts.CanonicalPayload.Hash(FieldEventManagement.Contracts.CanonicalPayload.Serialize(ungrantedPayload))
        }, CancellationToken.None);
        Assert.Equal(HttpStatusCode.Forbidden, ungranted.StatusCode);
        await using (var verification = fixture.Database.CreateContext())
        {
            var persisted = Assert.Single(await verification.Events.Where(value => value.MessageId == envelope.MessageId).ToArrayAsync(CancellationToken.None));
            Assert.Equal(payload.Title, persisted.Title);
            Assert.Equal(envelope.PayloadHash, persisted.PayloadHash);
            Assert.False(await verification.Events.AnyAsync(value => value.ExternalEventId == ungrantedPayload.ExternalEventId, CancellationToken.None));
        }
        using var humanData = await machine.GetAsync("/api/v1/events", CancellationToken.None);
        Assert.Equal(HttpStatusCode.Forbidden, humanData.StatusCode);
        using var hub = await machine.PostAsync("/hubs/events/negotiate?negotiateVersion=1", null, CancellationToken.None);
        Assert.Equal(HttpStatusCode.Forbidden, hub.StatusCode);
        using var human = fixture.Browser();
        var humanTokens = await fixture.HumanTokensAsync(human);
        human.DefaultRequestHeaders.Authorization = new("Bearer", humanTokens.GetProperty("access_token").GetString());
        using var denied = await human.PostAsJsonAsync("/api/v1/ingestion/events", envelope, CancellationToken.None);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        using var detail = await human.GetAsync($"/api/v1/events/{receipt.EventId}", CancellationToken.None);
        Assert.Equal(HttpStatusCode.OK, detail.StatusCode);
        var data = await detail.Content.ReadFromJsonAsync<EventDetail>(CancellationToken.None);
        Assert.Equal(EventStatus.New, data!.Event.Status);
    }

    [Fact]
    public async Task HumanReadsAreAuthenticatedPagedAndTechnicianAggregatesOnlyTheirOwnEvents()
    {
        using var client = fixture.Browser();
        using var missing = await client.GetAsync("/api/v1/events", CancellationToken.None);
        Assert.Equal(HttpStatusCode.Unauthorized, missing.StatusCode);
        using var hubMissing = await client.PostAsync("/hubs/events/negotiate?negotiateVersion=1", null, CancellationToken.None);
        Assert.Equal(HttpStatusCode.Unauthorized, hubMissing.StatusCode);
        var tokens = await fixture.HumanTokensAsync(client);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.GetProperty("access_token").GetString());
        using var list = await client.GetAsync("/api/v1/events?skip=0&take=25", CancellationToken.None);
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        var page = await list.Content.ReadFromJsonAsync<EventPage>(CancellationToken.None);
        Assert.NotNull(page);
        using var invalid = await client.GetAsync("/api/v1/events?take=101", CancellationToken.None);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        using var deniedOrigin = new HttpRequestMessage(HttpMethod.Post, "/hubs/events/negotiate?negotiateVersion=1");
        deniedOrigin.Headers.Add("Origin", "https://unapproved.invalid");
        using var origin = await client.SendAsync(deniedOrigin, CancellationToken.None);
        Assert.Equal(HttpStatusCode.Forbidden, origin.StatusCode);
        using var technician = fixture.Browser();
        var technicianTokens = await fixture.HumanTokensAsync(technician, technician: true);
        technician.DefaultRequestHeaders.Authorization = new("Bearer", technicianTokens.GetProperty("access_token").GetString());
        using var denied = await technician.GetAsync("/api/v1/events", CancellationToken.None);
        Assert.Equal(HttpStatusCode.OK, denied.StatusCode);
        var ownPage = await denied.Content.ReadFromJsonAsync<EventPage>(CancellationToken.None);
        Assert.Empty(ownPage!.Items);
        using var aggregate = await technician.GetAsync("/api/v1/events/summary", CancellationToken.None);
        Assert.Equal(HttpStatusCode.OK, aggregate.StatusCode);
        var totals = await aggregate.Content.ReadFromJsonAsync<SummaryCounts>(CancellationToken.None);
        // The aggregate covers only the technician's own authorized events, never the dispatcher's set.
        Assert.Equal(ownPage!.Total, totals!.Total);
        using var deniedHub = await technician.PostAsync("/hubs/events/negotiate?negotiateVersion=1", null, CancellationToken.None);
        Assert.Equal(HttpStatusCode.OK, deniedHub.StatusCode);
    }
}
