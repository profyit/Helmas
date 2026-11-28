using System.Net;
using System.Text.Json;
using Lib.Net.Http.WebPush;
using Lib.Net.Http.WebPush.Authentication;
using Microsoft.Extensions.Options;
using PushSubscription = FieldEventManagement.Backend.Persistence.Entities.PushSubscription;

namespace FieldEventManagement.Backend.Features.Push;

public enum PushOutcome { Accepted, Expired, Retry, Rejected, Suppressed }
public sealed record PushSendResult(PushOutcome Outcome, string? ErrorCode = null, TimeSpan? RetryAfter = null);
public interface IPushSender
{
    Task<PushSendResult> SendAsync(PushSubscription subscription, Guid notificationId, CancellationToken cancellationToken);
}
public sealed class PushSender(HttpClient http, PushSecrets secrets, PushEndpointPolicy policy, IOptions<PushOptions> options, TimeProvider clock) : IPushSender
{
    public async Task<PushSendResult> SendAsync(PushSubscription subscription, Guid notificationId, CancellationToken cancellationToken)
    {
        if (!options.Value.Enabled) return new(PushOutcome.Suppressed, "push-disabled");
        var endpoint = secrets.Unprotect(subscription.Endpoint);
        if (!policy.ValidUri(endpoint)) return new(PushOutcome.Rejected, "invalid-endpoint");
        var target = new Lib.Net.Http.WebPush.PushSubscription { Endpoint = endpoint };
        target.SetKey(PushEncryptionKeyName.P256DH, secrets.Unprotect(subscription.P256dh));
        target.SetKey(PushEncryptionKeyName.Auth, secrets.Unprotect(subscription.Auth));
        var sender = new PushServiceClient(http) { AutoRetryAfter = false };
        var payload = JsonSerializer.Serialize(new
        {
            notification = new
            {
                title = "Field event update",
                body = "Open your workspace to view your notifications.",
                tag = notificationId.ToString(),
                data = new { notificationId, onActionClick = new { @default = new { operation = "navigateLastFocusedOrOpen", url = "/notifications" } } }
            }
        });
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(options.Value.SendTimeout);
        using var authentication = new VapidAuthentication(options.Value.PublicKey, options.Value.PrivateKey) { Subject = options.Value.Subject };
        try
        {
            await sender.RequestPushMessageDeliveryAsync(target, new PushMessage(payload) { TimeToLive = options.Value.TimeToLiveSeconds, Topic = notificationId.ToString("N") },
                authentication, deadline.Token);
            return new(PushOutcome.Accepted);
        }
        catch (PushServiceClientException exception)
        {
            var code = "provider-" + (int)exception.StatusCode;
            if (exception.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone) return new(PushOutcome.Expired, code);
            if (exception.StatusCode == HttpStatusCode.TooManyRequests || (int)exception.StatusCode >= 500)
            {
                var after = exception.Headers?.RetryAfter;
                return new(PushOutcome.Retry, code, after?.Delta ?? (after?.Date is { } date ? date - clock.GetUtcNow() : null));
            }
            return new(PushOutcome.Rejected, code);
        }
    }
}
