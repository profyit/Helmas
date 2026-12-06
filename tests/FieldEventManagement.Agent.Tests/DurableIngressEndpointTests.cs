using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FieldEventManagement.Agent.Delivery;
using FieldEventManagement.Agent.Persistence;
using FieldEventManagement.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FieldEventManagement.Agent.Tests;

[Trait("TestType", "Component")]
public sealed class DurableIngressEndpointTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task WrappedStorageFailureIsRetryableButUnrelatedProgrammingFailureIsNot(bool storageFailure)
    {
        await using var factory = new AgentTestApplication();
        using var client = factory.CreateSourceClient();
        factory.DatabaseWriteException = storageFailure
            ? new InvalidOperationException("Provider failure", new Microsoft.Data.Sqlite.SqliteException("Unavailable", 14))
            : new InvalidOperationException("Unrelated programming failure");
        var payload = CanonicalPayloadTests.Valid();
        using var failed = await client.PostAsJsonAsync("/api/v1/source/events", payload, CancellationToken.None);
        Assert.Equal(storageFailure ? HttpStatusCode.ServiceUnavailable : HttpStatusCode.InternalServerError, failed.StatusCode);
        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<AgentDbContext>();
        Assert.Empty(await database.IngestionReceipts.ToListAsync(CancellationToken.None));
        factory.DatabaseWriteException = null;
        using var recovered = await client.PostAsJsonAsync("/api/v1/source/events", payload, CancellationToken.None);
        Assert.Equal(HttpStatusCode.Accepted, recovered.StatusCode);
        Assert.Single(await database.IngestionReceipts.ToListAsync(CancellationToken.None));
    }

    [Fact]
    public async Task OperatorSummaryAndDependencyHealthUseTheirRealBoundaries()
    {
        await using var factory = new AgentTestApplication();
        using var client = factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        client.DefaultRequestHeaders.Add("X-Operator-Key", "incorrect-key");
        using (var rejected = await client.GetAsync("/api/v1/operations/queue/summary", CancellationToken.None))
            Assert.Equal(HttpStatusCode.Unauthorized, rejected.StatusCode);
        client.DefaultRequestHeaders.Remove("X-Operator-Key");
        client.DefaultRequestHeaders.Add("X-Operator-Key", factory.OperatorKey);
        using (var summary = await client.GetAsync("/api/v1/operations/queue/summary", CancellationToken.None))
        {
            Assert.Equal(HttpStatusCode.OK, summary.StatusCode);
            using var body = JsonDocument.Parse(await summary.Content.ReadAsStringAsync(CancellationToken.None));
            Assert.Equal(0, body.RootElement.GetProperty("measurement").GetProperty("outstandingItems").GetInt64());
            Assert.Empty(body.RootElement.GetProperty("statuses").EnumerateArray());
        }
        using (var invalid = await client.GetAsync("/api/v1/operations/queue/dead-letters?skip=-1", CancellationToken.None))
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        using (var missing = await client.PostAsync($"/api/v1/operations/queue/{Guid.NewGuid()}/replay", null, CancellationToken.None))
            Assert.Equal(HttpStatusCode.Conflict, missing.StatusCode);
        factory.BackendResponse = (request, _) =>
        {
            Assert.Equal("/health/live", request.RequestUri!.AbsolutePath);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        };
        using var health = await client.GetAsync("/health/dependencies", CancellationToken.None);
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        Assert.Equal("Healthy", await health.Content.ReadAsStringAsync(CancellationToken.None));
    }
    [Fact]
    public async Task HttpReceiptIsDurableAndSourceIdentityIsDerivedBeforeDuplicateCapacityHandling()
    {
        await using var factory = new AgentTestApplication { Capacity = 1 };
        using var client = factory.CreateSourceClient();
        var body = new { schemaVersion = 1, sourceId = "spoofed", externalEventId = "http-1", type = "alarm", title = "Pump", priority = 2, occurredAtUtc = "2026-11-27T10:15:00Z" };
        using var accepted = await client.PostAsJsonAsync("/api/v1/source/events", body, CancellationToken.None);
        Assert.Equal(HttpStatusCode.Accepted, accepted.StatusCode);
        var receipt = await accepted.Content.ReadFromJsonAsync<SourceReceipt>(CancellationToken.None);
        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<AgentDbContext>();
        var persisted = await database.IngestionReceipts.AsNoTracking().SingleAsync(CancellationToken.None);
        Assert.Equal(receipt!.MessageId, persisted.MessageId);
        Assert.Equal("fixture-source", persisted.SourceId);
        using var duplicate = await client.PostAsJsonAsync("/api/v1/source/events", body, CancellationToken.None);
        Assert.Equal(HttpStatusCode.Accepted, duplicate.StatusCode);
        Assert.Equal(receipt, await duplicate.Content.ReadFromJsonAsync<SourceReceipt>(CancellationToken.None));
        using var conflict = await client.PostAsJsonAsync("/api/v1/source/events", body with { title = "Changed" }, CancellationToken.None);
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        using var full = await client.PostAsJsonAsync("/api/v1/source/events", body with { externalEventId = "new-identity" }, CancellationToken.None);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, full.StatusCode);
        Assert.Single(await database.IngestionReceipts.ToListAsync(CancellationToken.None));
    }

    [Fact]
    public async Task InvalidInputAndDiskFailureAreNeverAcknowledged()
    {
        await using var factory = new AgentTestApplication();
        using var client = factory.CreateSourceClient();
        using var invalid = await client.PostAsJsonAsync("/api/v1/source/events", CanonicalPayloadTests.Valid() with { Priority = 0 }, CancellationToken.None);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        factory.Storage.Throw = true;
        using var failed = await client.PostAsJsonAsync("/api/v1/source/events", CanonicalPayloadTests.Valid(), CancellationToken.None);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, failed.StatusCode);
        factory.Storage.Throw = false;
        factory.FailDatabaseWrites = true;
        using var writeFailure = await client.PostAsJsonAsync("/api/v1/source/events", CanonicalPayloadTests.Valid(), CancellationToken.None);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, writeFailure.StatusCode);
        factory.FailDatabaseWrites = false;
        factory.FailCommit = true;
        using var commitFailure = await client.PostAsJsonAsync("/api/v1/source/events", CanonicalPayloadTests.Valid(), CancellationToken.None);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, commitFailure.StatusCode);
        factory.FailCommit = false;
        await using var scope = factory.Services.CreateAsyncScope();
        Assert.Empty(await scope.ServiceProvider.GetRequiredService<AgentDbContext>().IngestionReceipts.ToListAsync(CancellationToken.None));
    }

    [Fact]
    public async Task SourceCannotUseOperatorEndpointsAndAuthenticatedReplayIsAuditedAndRedacted()
    {
        await using var factory = new AgentTestApplication { Capacity = 1, QueueResponse = _ => new(DeliveryDisposition.DeadLetter, "http-400") };
        using var source = factory.CreateSourceClient();
        using var denied = await source.GetAsync("/api/v1/operations/queue/dead-letters", CancellationToken.None);
        Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
        using var accepted = await source.PostAsJsonAsync("/api/v1/source/events", CanonicalPayloadTests.Valid() with { Description = "private-payload" }, CancellationToken.None);
        var receipt = await accepted.Content.ReadFromJsonAsync<SourceReceipt>(CancellationToken.None);
        using var client = factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        client.DefaultRequestHeaders.Add("X-Operator-Key", factory.OperatorKey);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while (true)
        {
            using var response = await client.GetAsync("/api/v1/operations/queue/dead-letters", deadline.Token);
            var text = await response.Content.ReadAsStringAsync(deadline.Token);
            using var json = JsonDocument.Parse(text);
            if (json.RootElement.GetArrayLength() == 1)
            { Assert.DoesNotContain("private-payload", text); Assert.DoesNotContain("payloadJson", text); break; }
            await Task.Delay(20, deadline.Token);
        }
        using var full = await source.PostAsJsonAsync("/api/v1/source/events", CanonicalPayloadTests.Valid() with { ExternalEventId = "full-with-dead-letter" }, deadline.Token);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, full.StatusCode);
        factory.QueueResponse = _ => new(DeliveryDisposition.Retry, "fixture-unavailable");
        using var replay = await client.PostAsync($"/api/v1/operations/queue/{receipt!.MessageId}/replay", null, deadline.Token);
        Assert.Equal(HttpStatusCode.NoContent, replay.StatusCode);
        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<AgentDbContext>();
        Assert.Contains(await database.QueueAudits.ToListAsync(deadline.Token), audit => audit.Action == QueueAuditAction.OperatorReplayed && audit.Actor == "fixture-operator");
        Assert.Single(await database.IngestionReceipts.ToListAsync(deadline.Token));
        using var sourceDenied = await client.PostAsJsonAsync("/api/v1/source/events", CanonicalPayloadTests.Valid(), deadline.Token);
        Assert.Equal(HttpStatusCode.Unauthorized, sourceDenied.StatusCode);
    }
}
