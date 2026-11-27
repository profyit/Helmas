namespace FieldEventManagement.Backend.Domain.Events;

public sealed class EventComment
{
    private EventComment() { }
    public Guid Id { get; private set; }
    public Guid EventId { get; private set; }
    public string AuthorUserId { get; private set; } = "";
    public string Text { get; private set; } = "";
    public DateTimeOffset CreatedAtUtc { get; private set; }

    internal static EventComment Create(Guid eventId, string authorId, string text, DateTimeOffset now, Guid? id = null) => new()
    {
        Id = id ?? Guid.CreateVersion7(now),
        EventId = eventId,
        AuthorUserId = authorId,
        Text = text,
        CreatedAtUtc = now
    };
}
