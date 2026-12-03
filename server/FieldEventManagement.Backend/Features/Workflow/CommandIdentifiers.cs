using FieldEventManagement.Backend.Persistence.Entities;

namespace FieldEventManagement.Backend.Features.Workflow;

// One instance survives EF execution-strategy retries. Allocate recipient identities
// on first use, then reuse them if the same operation must be attempted again.
public sealed class CommandIdentifiers(TimeProvider clock)
{
    public Guid ReceiptId { get; } = Guid.CreateVersion7(clock.GetUtcNow());
    public Guid HistoryId { get; } = Guid.CreateVersion7(clock.GetUtcNow());
    public Guid RequestHistoryId { get; } = Guid.CreateVersion7(clock.GetUtcNow());
    public Guid CommentId { get; } = Guid.CreateVersion7(clock.GetUtcNow());
    public Guid RequestId { get; } = Guid.CreateVersion7(clock.GetUtcNow());
    public Guid DispatcherInvalidationId { get; } = Guid.CreateVersion7(clock.GetUtcNow());
    public Guid AvailableInvalidationId { get; } = Guid.CreateVersion7(clock.GetUtcNow());
    private readonly Dictionary<(string User, NotificationKind Kind), (Guid Notification, Guid Outbox)> notifications = [];
    private readonly Dictionary<string, Guid> invalidations = new(StringComparer.Ordinal);
    public (Guid Notification, Guid Outbox) Notification(string user, NotificationKind kind)
    {
        var key = (user, kind);
        if (!notifications.TryGetValue(key, out var ids))
            notifications.Add(key, ids = (Guid.CreateVersion7(clock.GetUtcNow()), Guid.CreateVersion7(clock.GetUtcNow())));
        return ids;
    }
    public Guid Invalidation(string user)
    {
        if (!invalidations.TryGetValue(user, out var id))
            invalidations.Add(user, id = Guid.CreateVersion7(clock.GetUtcNow()));
        return id;
    }
}
