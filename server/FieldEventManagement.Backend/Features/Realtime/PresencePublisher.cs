using Microsoft.AspNetCore.SignalR;
using OpenIddict.Abstractions;

namespace FieldEventManagement.Backend.Features.Realtime;

public sealed class PresencePublisher(LiveRecipients recipients, IHubContext<EventHub, IEventClient> hub, EventConnections connections)
{
    public async Task<HashSet<string>> OnlineUsersAsync(CancellationToken cancellationToken)
    {
        var eligible = (await recipients.EligibleAsync(null, cancellationToken, available: true)).ToHashSet(StringComparer.Ordinal);
        return connections.Snapshot().Where(pair => eligible.Contains(pair.Key)).Select(pair => pair.Value.GetClaim(OpenIddictConstants.Claims.Subject))
            .OfType<string>().ToHashSet(StringComparer.Ordinal);
    }
    public async Task PublishAsync(CancellationToken cancellationToken)
    {
        var dispatchers = await recipients.EligibleAsync(null, cancellationToken);
        await hub.Clients.Clients(dispatchers).PresenceChanged().WaitAsync(cancellationToken);
    }
}
