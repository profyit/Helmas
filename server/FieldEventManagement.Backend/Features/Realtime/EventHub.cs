using System.Collections.Concurrent;
using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Serialization;
using FieldEventManagement.Backend.Authentication;
using FieldEventManagement.Backend.Persistence;
using FieldEventManagement.Backend.Persistence.Entities;
using Microsoft.AspNetCore.SignalR;
using OpenIddict.Abstractions;

namespace FieldEventManagement.Backend.Features.Realtime;

[JsonConverter(typeof(InvalidationKindConverter))]
public enum InvalidationKind { EventCreated = 1, EventChanged, AvailableEventsChanged }

// Outbox payloads written before invalidations carried the numeric enum still hold
// the legacy name; read both so queued rows are not lost when the column changes.
public sealed class InvalidationKindConverter : JsonConverter<InvalidationKind>
{
    public override InvalidationKind Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType switch
        {
            JsonTokenType.Number => (InvalidationKind)reader.GetInt32(),
            JsonTokenType.String when Enum.TryParse<InvalidationKind>(reader.GetString(), out var kind) => kind,
            _ => throw new JsonException("Unknown invalidation kind.")
        };
    public override void Write(Utf8JsonWriter writer, InvalidationKind value, JsonSerializerOptions options) =>
        writer.WriteNumberValue((int)value);
}

public sealed record EventInvalidation(Guid OperationId, Guid? EventId, InvalidationKind Kind);
public sealed record NotificationMessage(Guid Id, Guid? EventId, NotificationKind Kind, string Title, string Message, DateTimeOffset CreatedAtUtc);
public interface IEventClient
{
    Task PresenceChanged();
    Task EventInvalidated(EventInvalidation message);
    Task NotificationReceived(NotificationMessage message);
}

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
            if (userId is not null && principal.GetClaim(OpenIddictConstants.Claims.Subject) != userId) continue;
            if (userId is null && !principal.IsInRole(available ? IdentityRoles.Technician : IdentityRoles.Dispatcher)) continue;
            if (!principal.IsInRole(IdentityRoles.Dispatcher) && !principal.IsInRole(IdentityRoles.Technician)) continue;
            // SignalR caches its principal. Revalidate before sends so a revoked/disabled
            // human session cannot keep receiving after an otherwise valid connection.
            if (await sessions.FindEligibleAsync(principal, cancellationToken) is not null) eligible.Add(id);
        }
        return eligible.ToArray();
    }
}
