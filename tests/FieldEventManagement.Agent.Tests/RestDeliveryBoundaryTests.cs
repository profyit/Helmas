using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FieldEventManagement.Agent.Authentication;
using FieldEventManagement.Agent.Delivery;
using FieldEventManagement.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace FieldEventManagement.Agent.Tests;

[Trait("TestType", "Component")]
public sealed class RestDeliveryBoundaryTests
{
    [Theory]
    [InlineData("null")]
    [InlineData("malformed")]
    [InlineData("empty-event")]
    [InlineData("wrong-message")]
    [InlineData("missing-time")]
    [InlineData("unknown-disposition")]
    public async Task SuccessfulHttpStatusCannotAcknowledgeAnInvalidReceipt(string fault)
    {
        await using var app = new AgentTestApplication();
        using var host = app.CreateClient();
        var envelope = Envelope();
        var calls = 0;
        app.BackendResponse = (_, _) =>
        {
            calls++;
            var receipt = new BackendReceipt(Guid.Parse("019b0000-0000-7000-8000-000000000002"), envelope.MessageId,
                new DateTimeOffset(2026, 12, 4, 10, 0, 0, TimeSpan.Zero), "created");
            receipt = fault switch
            {
                "empty-event" => receipt with { EventId = Guid.Empty },
                "wrong-message" => receipt with { AcceptedMessageId = Guid.Parse("019b0000-0000-7000-8000-000000000003") },
                "missing-time" => receipt with { PersistedAtUtc = default },
                "unknown-disposition" => receipt with { Disposition = "unexpected" },
                _ => receipt
            };
            HttpContent content = fault switch
            {
                "null" => new StringContent("null", System.Text.Encoding.UTF8, "application/json"),
                "malformed" => new StringContent("{broken", System.Text.Encoding.UTF8, "application/json"),
                _ => JsonContent.Create(receipt)
            };
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
        };
        await using var scope = app.Services.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<RestEventTransport>().DeliverAsync(envelope, CancellationToken.None);
        Assert.Equal(DeliveryDisposition.Retry, result.Disposition);
        Assert.Equal("invalid-receipt", result.ErrorCode);
        Assert.Null(result.RetryAfter);
        Assert.Equal(1, calls);
    }

    [Theory]
    [InlineData("future-date", 37)]
    [InlineData("past-date", null)]
    [InlineData("zero", null)]
    [InlineData("absent", null)]
    public async Task RetryAfterUsesTheInjectedClockAndNeverReturnsANonpositiveDelay(string header, int? seconds)
    {
        await using var app = new AgentTestApplication();
        using var host = app.CreateClient();
        var clock = new FixedClock();
        app.BackendResponse = (_, _) =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
            response.Headers.RetryAfter = header switch
            {
                "future-date" => new RetryConditionHeaderValue(clock.GetUtcNow().AddSeconds(37)),
                "past-date" => new RetryConditionHeaderValue(clock.GetUtcNow().AddSeconds(-1)),
                "zero" => new RetryConditionHeaderValue(TimeSpan.Zero),
                _ => null
            };
            return Task.FromResult(response);
        };
        var transport = new RestEventTransport(app.Services.GetRequiredService<IHttpClientFactory>(), app.Services.GetRequiredService<MachineTokenCache>(), clock);
        var result = await transport.DeliverAsync(Envelope(), CancellationToken.None);
        Assert.Equal(DeliveryDisposition.Retry, result.Disposition);
        Assert.Equal("http-503", result.ErrorCode);
        Assert.Equal(seconds is { } duration ? TimeSpan.FromSeconds(duration) : (TimeSpan?)null, result.RetryAfter);
    }

    [Fact]
    public async Task UnauthorizedThenAcceptedReplayRefreshesCredentialsWithoutChangingTheEnvelope()
    {
        await using var app = new AgentTestApplication();
        using var host = app.CreateClient();
        var envelope = Envelope();
        var calls = 0;
        app.BackendResponse = async (request, cancellationToken) =>
        {
            calls++;
            Assert.Equal("fixture-token-" + calls, request.Headers.Authorization?.Parameter);
            Assert.Equal(envelope, await request.Content!.ReadFromJsonAsync<DeliveryEnvelope>(cancellationToken));
            return calls == 1 ? new HttpResponseMessage(HttpStatusCode.Unauthorized)
                : new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(new BackendReceipt(
                    Guid.Parse("019b0000-0000-7000-8000-000000000002"), envelope.MessageId,
                    new DateTimeOffset(2026, 12, 4, 10, 0, 0, TimeSpan.Zero), "alreadyAccepted"))
                };
        };
        await using var scope = app.Services.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<RestEventTransport>().DeliverAsync(envelope, CancellationToken.None);
        Assert.Equal(DeliveryDisposition.Delivered, result.Disposition);
        Assert.Equal(2, calls);
        Assert.Equal(2, app.TokenRequests);
    }

    [Fact]
    public async Task CallerCancellationDuringHttpDeliveryPropagatesWithoutAcknowledgingOrRetrying()
    {
        await using var app = new AgentTestApplication();
        using var host = app.CreateClient();
        using var cancellation = new CancellationTokenSource();
        var calls = 0;
        app.BackendResponse = async (_, token) =>
        {
            calls++;
            Assert.True(token.CanBeCanceled);
            cancellation.Cancel();
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            throw new InvalidOperationException("Cancelled delivery must not complete.");
        };
        await using var scope = app.Services.CreateAsyncScope();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => scope.ServiceProvider.GetRequiredService<RestEventTransport>().DeliverAsync(Envelope(), cancellation.Token));
        Assert.Equal(1, calls);
    }

    private static DeliveryEnvelope Envelope()
    {
        var payload = CanonicalPayloadTests.Valid();
        return new(Guid.CreateVersion7(), payload, CanonicalPayload.Hash(CanonicalPayload.Serialize(payload)));
    }
    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 12, 4, 10, 0, 0, TimeSpan.Zero);
    }
}
