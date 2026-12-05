using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FieldEventManagement.Agent.Authentication;
using FieldEventManagement.Contracts;

namespace FieldEventManagement.Agent.Delivery;

public sealed class RestEventTransport(IHttpClientFactory clients, MachineTokenCache tokens, TimeProvider clock) : IEventTransport
{
    public async Task<DeliveryResult> DeliverAsync(DeliveryEnvelope envelope, CancellationToken cancellationToken)
    {
        using var client = clients.CreateClient(AgentAuthenticationRegistration.BackendClientName);
        for (var authenticationAttempt = 0; authenticationAttempt < MachineTokenCache.MaximumAuthenticationAttempts; authenticationAttempt++)
        {
            using var response = await client.PostAsJsonAsync("/api/v1/ingestion/events", envelope, cancellationToken);
            if (response.StatusCode == HttpStatusCode.Unauthorized && authenticationAttempt == 0)
            {
                await tokens.InvalidateAsync(cancellationToken);
                continue;
            }
            return response.IsSuccessStatusCode
                ? await ReadReceiptAsync(response.Content, envelope.MessageId, cancellationToken)
                : ClassifyFailure(response);
        }
        throw new InvalidOperationException("Authentication retry budget exhausted.");
    }

    // HTTP success acknowledges delivery only when the durable receipt matches the submitted message.
    private static async Task<DeliveryResult> ReadReceiptAsync(HttpContent content, Guid messageId, CancellationToken cancellationToken)
    {
        try
        {
            var receipt = await content.ReadFromJsonAsync<BackendReceipt>(cancellationToken);
            return ValidReceipt(receipt, messageId) ? DeliveryResult.Success : new(DeliveryDisposition.Retry, "invalid-receipt");
        }
        catch (JsonException) { return new(DeliveryDisposition.Retry, "invalid-receipt"); }
    }

    private static bool ValidReceipt(BackendReceipt? receipt, Guid messageId) => receipt is not null
        && receipt.AcceptedMessageId == messageId && receipt.EventId != Guid.Empty
        && HasAcceptedDisposition(receipt)
        && receipt.PersistedAtUtc != default;

    private static bool HasAcceptedDisposition(BackendReceipt receipt) =>
        receipt.GetDisposition() is IngestionReceiptDisposition.Created or IngestionReceiptDisposition.AlreadyAccepted;

    private DeliveryResult ClassifyFailure(HttpResponseMessage response)
    {
        var code = "http-" + (int)response.StatusCode;
        if (response.StatusCode is HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests || (int)response.StatusCode >= 500)
            return new(DeliveryDisposition.Retry, code, RetryDelay(response));
        return new(DeliveryDisposition.DeadLetter, code);
    }

    private TimeSpan? RetryDelay(HttpResponseMessage response)
    {
        var retry = response.Headers.RetryAfter;
        if (retry is null) return null;
        var delay = RetryHint(retry);
        return delay > TimeSpan.Zero ? delay : null;
    }

    private TimeSpan? RetryHint(System.Net.Http.Headers.RetryConditionHeaderValue retry) =>
        retry.Delta ?? (retry.Date - clock.GetUtcNow());
}
