using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Lib.Net.Http.WebPush;
using Lib.Net.Http.WebPush.Authentication;
using Microsoft.Extensions.Options;
using PushSubscription = FieldEventManagement.Backend.Persistence.Entities.PushSubscription;

namespace FieldEventManagement.Backend.Features.Push;

public enum PushOutcome { Accepted, Expired, Retry, Rejected, Suppressed }
public sealed record PushSendResult(PushOutcome Outcome, string? ErrorCode = null, TimeSpan? RetryAfter = null);
public sealed record PushNotification(Guid Id, Guid? EventId);
public interface IPushSender
{
    Task<PushSendResult> SendAsync(PushSubscription subscription, PushNotification notification, CancellationToken cancellationToken);
}
public sealed class PushSender(HttpClient http, PushSecrets secrets, PushEndpointPolicy policy, IOptions<PushOptions> options, TimeProvider clock) : IPushSender
{
    public async Task<PushSendResult> SendAsync(PushSubscription subscription, PushNotification notification, CancellationToken cancellationToken)
    {
        if (!options.Value.Enabled) return new(PushOutcome.Suppressed, "push-disabled");
        var endpoint = secrets.Unprotect(subscription.Endpoint);
        if (!policy.ValidUri(endpoint)) return new(PushOutcome.Rejected, "invalid-endpoint");
        var target = new Lib.Net.Http.WebPush.PushSubscription { Endpoint = endpoint };
        target.SetKey(PushEncryptionKeyName.P256DH, secrets.Unprotect(subscription.P256dh));
        target.SetKey(PushEncryptionKeyName.Auth, secrets.Unprotect(subscription.Auth));
        var sender = new PushServiceClient(http) { AutoRetryAfter = false };
        var payload = CreatePayload(notification);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(options.Value.SendTimeout);
        using var authentication = new VapidAuthentication(options.Value.PublicKey, options.Value.PrivateKey) { Subject = options.Value.Subject };
        try
        {
            await sender.RequestPushMessageDeliveryAsync(target, new PushMessage(payload) { TimeToLive = options.Value.TimeToLiveSeconds, Topic = notification.Id.ToString("N") },
                authentication, deadline.Token);
            return new(PushOutcome.Accepted);
        }
        catch (PushServiceClientException exception)
        {
            return ClassifyFailure(exception);
        }
    }

    private PushSendResult ClassifyFailure(PushServiceClientException exception)
    {
        var code = "provider-" + (int)exception.StatusCode;
        var outcome = ClassifyStatus(exception.StatusCode);
        return new(outcome, code, outcome == PushOutcome.Retry ? RetryDelay(exception.Headers?.RetryAfter) : null);
    }

    private static PushOutcome ClassifyStatus(HttpStatusCode status) => status switch
    {
        HttpStatusCode.NotFound or HttpStatusCode.Gone => PushOutcome.Expired,
        HttpStatusCode.TooManyRequests => PushOutcome.Retry,
        >= HttpStatusCode.InternalServerError => PushOutcome.Retry,
        _ => PushOutcome.Rejected
    };

    private TimeSpan? RetryDelay(RetryConditionHeaderValue? after)
    {
        if (after is null) return null;
        if (after.Delta is { } delta) return delta;
        return after.Date is { } date ? date - clock.GetUtcNow() : null;
    }

    private static string CreatePayload(PushNotification notification)
    {
        return JsonSerializer.Serialize(new
        {
            notification = new
            {
                title = "Field event update",
                body = "Open your workspace to view your notifications.",
                tag = notification.Id.ToString(),
                data = new { notificationId = notification.Id, onActionClick = new { @default = new { operation = "navigateLastFocusedOrOpen", url = notification.EventId is { } eventId ? $"/events/{eventId:D}" : "/notifications" } } }
            }
        });
    }
}
