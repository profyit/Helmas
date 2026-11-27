using FieldEventManagement.Backend.Persistence.Entities;

namespace FieldEventManagement.Backend.Features.Workflow;

// Generated once before EF execution-strategy retries. Current application users
// are provisioned administratively; no user-registration business command exists.
public sealed class CommandIdentifiers(IEnumerable<string> userIds, TimeProvider clock)
{
    public Guid ReceiptId { get; } = Guid.CreateVersion7(clock.GetUtcNow());
    public Guid HistoryId { get; } = Guid.CreateVersion7(clock.GetUtcNow());
    public Guid RequestHistoryId { get; } = Guid.CreateVersion7(clock.GetUtcNow());
    public Guid CommentId { get; } = Guid.CreateVersion7(clock.GetUtcNow());
    public Guid RequestId { get; } = Guid.CreateVersion7(clock.GetUtcNow());
    public Guid DispatcherInvalidationId { get; } = Guid.CreateVersion7(clock.GetUtcNow());
    public Guid AvailableInvalidationId { get; } = Guid.CreateVersion7(clock.GetUtcNow());
    private readonly Dictionary<(string User, NotificationKind Kind), (Guid Notification, Guid Outbox)> notifications = userIds
        .SelectMany(user => Enum.GetValues<NotificationKind>().Select(kind => (User: user, Kind: kind)))
        .ToDictionary(key => key, _ => (Guid.CreateVersion7(clock.GetUtcNow()), Guid.CreateVersion7(clock.GetUtcNow())));
    private readonly Dictionary<string, Guid> invalidations = userIds.ToDictionary(user => user, _ => Guid.CreateVersion7(clock.GetUtcNow()), StringComparer.Ordinal);
    public (Guid Notification, Guid Outbox) Notification(string user, NotificationKind kind) => notifications[(user, kind)];
    public Guid Invalidation(string user) => invalidations[user];
}
