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
            if (response.IsSuccessStatusCode)
            {
                try
                {
                    var receipt = await response.Content.ReadFromJsonAsync<BackendReceipt>(cancellationToken);
                    return receipt is not null && receipt.AcceptedMessageId == envelope.MessageId && receipt.EventId != Guid.Empty
                        && receipt.GetDisposition() is IngestionReceiptDisposition.Created or IngestionReceiptDisposition.AlreadyAccepted && receipt.PersistedAtUtc != default
                        ? DeliveryResult.Success : new(DeliveryDisposition.Retry, "invalid-receipt");
                }
                catch (JsonException) { return new(DeliveryDisposition.Retry, "invalid-receipt"); }
            }
            var code = "http-" + (int)response.StatusCode;
            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
                return new(DeliveryDisposition.DeadLetter, code);
            if (response.StatusCode is HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests || (int)response.StatusCode >= 500)
            {
                var retry = response.Headers.RetryAfter;
                var delay = retry?.Delta ?? (retry?.Date - clock.GetUtcNow());
                return new(DeliveryDisposition.Retry, code, delay > TimeSpan.Zero ? delay : null);
            }
            return new(DeliveryDisposition.DeadLetter, code);
        }
        throw new InvalidOperationException("Authentication retry budget exhausted.");
    }
}
