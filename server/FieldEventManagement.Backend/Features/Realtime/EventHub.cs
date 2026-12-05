using System.Collections.Concurrent;
using System.Security.Claims;
using FieldEventManagement.Backend.Authentication;
using FieldEventManagement.Backend.Persistence;
using Microsoft.AspNetCore.SignalR;
using OpenIddict.Abstractions;

namespace FieldEventManagement.Backend.Features.Realtime;

public sealed class EventConnections
{
    private readonly ConcurrentDictionary<string, ClaimsPrincipal> connections = new(StringComparer.Ordinal);
    public void Add(string id, ClaimsPrincipal principal) => connections[id] = principal;
    public void Remove(string id) => connections.TryRemove(id, out _);
    public KeyValuePair<string, ClaimsPrincipal>[] Snapshot() => connections.ToArray();
}

public sealed class EventHub(EventConnections connections, PresencePublisher presence) : Hub<IEventClient>
{
    public override async Task OnConnectedAsync()
    {
        connections.Add(Context.ConnectionId, Context.User!);
        await base.OnConnectedAsync();
        if (Context.User!.IsInRole(IdentityRoles.Technician)) await presence.PublishAsync(Context.ConnectionAborted);
    }
    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        connections.Remove(Context.ConnectionId);
        await base.OnDisconnectedAsync(exception);
        if (Context.User!.IsInRole(IdentityRoles.Technician)) await presence.PublishAsync(CancellationToken.None);
    }
}

public sealed class LiveRecipients(EventConnections connections, HumanSessions sessions, TimeProvider clock)
{
    public async Task<string[]> EligibleAsync(string? userId, CancellationToken cancellationToken, bool available = false)
    {
        var eligible = new List<string>();
        foreach (var (id, principal) in connections.Snapshot())
        {
            if (principal.GetExpirationDate() is { } expiration && expiration <= clock.GetUtcNow()) continue;
            if (!MatchesAudience(principal, userId, available)) continue;
            // SignalR caches its principal. Revalidate before sends so a revoked/disabled
            // human session cannot keep receiving after an otherwise valid connection.
            if (await sessions.FindEligibleAsync(principal, cancellationToken) is not null) eligible.Add(id);
        }
        return eligible.ToArray();
    }

    private static bool MatchesAudience(ClaimsPrincipal principal, string? userId, bool available)
    {
        if (userId is null)
            return principal.IsInRole(available ? IdentityRoles.Technician : IdentityRoles.Dispatcher);
        return principal.GetClaim(OpenIddictConstants.Claims.Subject) == userId
            && (principal.IsInRole(IdentityRoles.Dispatcher) || principal.IsInRole(IdentityRoles.Technician));
    }
}
