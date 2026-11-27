using FieldEventManagement.Backend.Domain.Events;
using FieldEventManagement.Backend.Persistence;
using Microsoft.EntityFrameworkCore;
using IngestionLimits = FieldEventManagement.Contracts.IngestionLimits;

namespace FieldEventManagement.Backend.Features.Events;

public static class EventQueries
{
    public const int DefaultPageSize = 25;
    public const int MaximumPageSize = 100;
    public static bool ValidPage(int? skip, int? take) => skip is null or >= 0 && take is null or > 0 and <= MaximumPageSize;
    public static bool Valid(EventQuery query) => ValidPage(query.Skip, query.Take)
        && (query.Status is null or "Active" || Enum.TryParse<EventStatus>(query.Status, out var status) && Enum.IsDefined(status) && status.ToString() == query.Status)
        && (query.Priority is null || Enum.TryParse<EventPriority>(query.Priority, out var priority) && Enum.IsDefined(priority) && priority.ToString() == query.Priority)
        && query.Type?.Length is not > IngestionLimits.Type && query.Search?.Length is not > IngestionLimits.Title && query.TechnicianId?.Length is not > EventLimits.UserId
        && query.Sort is null or "receivedAtUtc" or "updatedAtUtc" or "priority" or "title" or "status";
    public static IQueryable<FieldEvent> Authorized(AppDbContext database, EventActor actor) => database.Events.AsNoTracking()
        .Where(value => actor.Role == ActorRole.Dispatcher || value.AssignedTechnicianId == actor.UserId);
    public static IQueryable<FieldEvent> Filter(IQueryable<FieldEvent> query, EventQuery filter)
    {
        if (filter.Status == "Active") query = query.Where(value => value.Status != EventStatus.Closed && value.Status != EventStatus.Cancelled);
        else if (filter.Status is { } status) { var parsed = Enum.Parse<EventStatus>(status); query = query.Where(value => value.Status == parsed); }
        if (filter.Priority is { } priority) { var parsed = Enum.Parse<EventPriority>(priority); query = query.Where(value => value.Priority == parsed); }
        if (filter.Type is { } type) query = query.Where(value => value.Type == type);
        if (filter.TechnicianId is { } technician) query = query.Where(value => value.AssignedTechnicianId == technician);
        if (!string.IsNullOrEmpty(filter.Search)) query = query.Where(value => value.Title.Contains(filter.Search));
        return query;
    }
    public static IOrderedQueryable<FieldEvent> Order(IQueryable<FieldEvent> query, EventQuery filter)
    {
        var ordered = (filter.Sort, filter.Descending) switch
        {
            ("priority", true) => query.OrderByDescending(value => value.Priority),
            ("priority", false) => query.OrderBy(value => value.Priority),
            ("title", true) => query.OrderByDescending(value => value.Title),
            ("title", false) => query.OrderBy(value => value.Title),
            ("status", true) => query.OrderByDescending(value => value.Status),
            ("status", false) => query.OrderBy(value => value.Status),
            ("updatedAtUtc", true) => query.OrderByDescending(value => value.UpdatedAtUtc),
            ("updatedAtUtc", false) => query.OrderBy(value => value.UpdatedAtUtc),
            (_, false) => query.OrderBy(value => value.ReceivedAtUtc),
            _ => query.OrderByDescending(value => value.ReceivedAtUtc)
        };
        return filter.Descending ? ordered.ThenByDescending(value => value.Id) : ordered.ThenBy(value => value.Id);
    }
    public static EventSummary Summary(FieldEvent value, EventActor actor) => new(value.Id, value.Title, value.Type,
        value.Priority.ToString(), value.Status.ToString(), value.OccurredAtUtc, value.ReceivedAtUtc, value.UpdatedAtUtc,
        Convert.ToBase64String(value.RowVersion), value.AssignedTechnicianId, FieldEvent.AllowedActions(value.Status, value.AssignedTechnicianId, actor));
}
