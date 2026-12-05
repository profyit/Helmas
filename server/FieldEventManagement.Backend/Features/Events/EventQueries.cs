using System.Linq.Expressions;
using FieldEventManagement.Backend.Domain.Events;
using FieldEventManagement.Backend.Persistence;
using Microsoft.EntityFrameworkCore;
using IngestionLimits = FieldEventManagement.Contracts.IngestionLimits;

namespace FieldEventManagement.Backend.Features.Events;

public static class EventQueries
{
    public const int DefaultPageSize = 25;
    public const int MaximumPageSize = 100;
    public static bool ValidPage(int? skip, int? take) => ValidSkip(skip) && ValidTake(take);
    private static bool ValidSkip(int? skip) => skip is null or >= 0;
    private static bool ValidTake(int? take) => take is null or > 0 and <= MaximumPageSize;
    public static bool Valid(EventQuery query) => ValidPage(query.Skip, query.Take) && ValidEnums(query) && ValidText(query);

    private static bool ValidEnums(EventQuery query) => Defined(query.Status) && Defined(query.Priority) && Defined(query.Sort);
    public static bool Defined<TEnum>(TEnum? value) where TEnum : struct, Enum => value is not { } selected || Enum.IsDefined(selected);

    private static bool ValidText(EventQuery query) => WithinLimit(query.Type, IngestionLimits.Type)
        && WithinLimit(query.Search, IngestionLimits.Title) && WithinLimit(query.TechnicianId, EventLimits.UserId);
    private static bool WithinLimit(string? value, int maximum) => value is null || value.Length <= maximum;
    public static IQueryable<FieldEvent> Authorized(AppDbContext database, EventActor actor) => database.Events.AsNoTracking()
        .Where(value => actor.Role == ActorRole.Dispatcher || value.AssignedTechnicianId == actor.UserId);
    public static IQueryable<FieldEvent> Filter(IQueryable<FieldEvent> query, EventQuery filter)
    {
        query = FilterStatus(query, filter.Status);
        query = FilterClassification(query, filter);
        if (!string.IsNullOrEmpty(filter.Search)) query = query.Where(value => value.Title.Contains(filter.Search));
        return query;
    }

    private static IQueryable<FieldEvent> FilterClassification(IQueryable<FieldEvent> query, EventQuery filter)
    {
        if (filter.Priority is { } priority) query = query.Where(value => value.Priority == priority);
        if (filter.Type is { } type) query = query.Where(value => value.Type == type);
        if (filter.TechnicianId is { } technician) query = query.Where(value => value.AssignedTechnicianId == technician);
        return query;
    }
    public static IOrderedQueryable<FieldEvent> Order(IQueryable<FieldEvent> query, EventQuery filter)
    {
        var ordered = filter.Sort switch
        {
            EventSort.Priority => OrderBy(query, value => value.Priority, filter.Descending),
            EventSort.Title => OrderBy(query, value => value.Title, filter.Descending),
            EventSort.Status => OrderBy(query, value => value.Status, filter.Descending),
            EventSort.UpdatedAtUtc => OrderBy(query, value => value.UpdatedAtUtc, filter.Descending),
            _ => OrderBy(query, value => value.ReceivedAtUtc, filter.Descending)
        };
        return filter.Descending ? ordered.ThenByDescending(value => value.Id) : ordered.ThenBy(value => value.Id);
    }

    private static IOrderedQueryable<FieldEvent> OrderBy<TKey>(IQueryable<FieldEvent> query,
        Expression<Func<FieldEvent, TKey>> key, bool descending) =>
        descending ? query.OrderByDescending(key) : query.OrderBy(key);

    private static IQueryable<FieldEvent> FilterStatus(IQueryable<FieldEvent> query, EventStatusFilter? status)
    {
        // EventStatusFilter mirrors EventStatus for concrete states; Active is the non-terminal view.
        if (status == EventStatusFilter.Active)
            return query.Where(value => value.Status != EventStatus.Closed && value.Status != EventStatus.Cancelled);
        if (status is null) return query;
        var selected = (EventStatus)status;
        return query.Where(value => value.Status == selected);
    }
    public static EventSummary Summary(FieldEvent value, EventActor actor) => new(value.Id, value.Title, value.Type,
        value.Priority, value.Status, value.OccurredAtUtc, value.ReceivedAtUtc, value.UpdatedAtUtc,
        Convert.ToBase64String(value.RowVersion), value.AssignedTechnicianId, FieldEvent.AllowedActions(value.Status, value.AssignedTechnicianId, actor));
}
