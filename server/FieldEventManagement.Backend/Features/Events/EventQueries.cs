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
    public static bool Valid(EventQuery query) => ValidPage(query.Skip, query.Take) && ValidEnums(query) && ValidText(query);

    private static bool ValidEnums(EventQuery query) => (query.Status is not { } status || Enum.IsDefined(status))
        && (query.Priority is not { } priority || Enum.IsDefined(priority))
        && (query.Sort is not { } sort || Enum.IsDefined(sort));

    private static bool ValidText(EventQuery query) => query.Type?.Length is not > IngestionLimits.Type && query.Search?.Length is not > IngestionLimits.Title && query.TechnicianId?.Length is not > EventLimits.UserId;
    public static IQueryable<FieldEvent> Authorized(AppDbContext database, EventActor actor) => database.Events.AsNoTracking()
        .Where(value => actor.Role == ActorRole.Dispatcher || value.AssignedTechnicianId == actor.UserId);
    public static IQueryable<FieldEvent> Filter(IQueryable<FieldEvent> query, EventQuery filter)
    {
        // EventStatusFilter mirrors EventStatus for concrete states; Active is the non-terminal view.
        if (filter.Status == EventStatusFilter.Active) query = query.Where(value => value.Status != EventStatus.Closed && value.Status != EventStatus.Cancelled);
        else if (filter.Status is { } status) { var selected = (EventStatus)status; query = query.Where(value => value.Status == selected); }
        if (filter.Priority is { } priority) query = query.Where(value => value.Priority == priority);
        if (filter.Type is { } type) query = query.Where(value => value.Type == type);
        if (filter.TechnicianId is { } technician) query = query.Where(value => value.AssignedTechnicianId == technician);
        if (!string.IsNullOrEmpty(filter.Search)) query = query.Where(value => value.Title.Contains(filter.Search));
        return query;
    }
    public static IOrderedQueryable<FieldEvent> Order(IQueryable<FieldEvent> query, EventQuery filter)
    {
        var ordered = (filter.Sort ?? EventSort.ReceivedAtUtc, filter.Descending) switch
        {
            (EventSort.Priority, true) => query.OrderByDescending(value => value.Priority),
            (EventSort.Priority, false) => query.OrderBy(value => value.Priority),
            (EventSort.Title, true) => query.OrderByDescending(value => value.Title),
            (EventSort.Title, false) => query.OrderBy(value => value.Title),
            (EventSort.Status, true) => query.OrderByDescending(value => value.Status),
            (EventSort.Status, false) => query.OrderBy(value => value.Status),
            (EventSort.UpdatedAtUtc, true) => query.OrderByDescending(value => value.UpdatedAtUtc),
            (EventSort.UpdatedAtUtc, false) => query.OrderBy(value => value.UpdatedAtUtc),
            (_, false) => query.OrderBy(value => value.ReceivedAtUtc),
            _ => query.OrderByDescending(value => value.ReceivedAtUtc)
        };
        return filter.Descending ? ordered.ThenByDescending(value => value.Id) : ordered.ThenBy(value => value.Id);
    }
    public static EventSummary Summary(FieldEvent value, EventActor actor) => new(value.Id, value.Title, value.Type,
        value.Priority, value.Status, value.OccurredAtUtc, value.ReceivedAtUtc, value.UpdatedAtUtc,
        Convert.ToBase64String(value.RowVersion), value.AssignedTechnicianId, FieldEvent.AllowedActions(value.Status, value.AssignedTechnicianId, actor));
}
