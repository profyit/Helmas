using Carter;
using FieldEventManagement.Backend.Authentication;
using FieldEventManagement.Backend.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using OpenIddict.Abstractions;

namespace FieldEventManagement.Backend.Features.Events;

public sealed class EventReadEndpoints : ICarterModule
{
    private const int DefaultPageSize = 25;
    private const int MaximumPageSize = 100;

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/events").WithTags("Events").RequireAuthorization(AuthPolicies.Dispatcher);
        group.MapGet("", ListAsync).WithName("ListEvents");
        group.MapGet("/{id:guid}", DetailAsync).WithName("GetEvent");
        group.MapGet("/{id:guid}/history", HistoryAsync).WithName("GetEventHistory");
        app.MapGet("/api/v1/notifications", InboxAsync).WithTags("Notifications").WithName("ListNotifications")
            .RequireAuthorization(AuthPolicies.Human);
    }

    private static bool ValidPage(int? skip, int? take) => skip is null or >= 0 && take is null or > 0 and <= MaximumPageSize;
    private static EventSummary Summary(Domain.Events.FieldEvent value) => new(value.Id, value.Title, value.Type,
        value.Priority.ToString(), value.Status.ToString(), value.OccurredAtUtc, value.ReceivedAtUtc, value.UpdatedAtUtc,
        Convert.ToBase64String(value.RowVersion));

    private static async Task<Results<Ok<EventPage>, BadRequest>> ListAsync(AppDbContext database, int? skip, int? take, CancellationToken cancellationToken)
    {
        if (!ValidPage(skip, take)) return TypedResults.BadRequest();
        var items = await database.Events.AsNoTracking().OrderByDescending(value => value.ReceivedAtUtc).ThenByDescending(value => value.Id)
            .Skip(skip ?? 0).Take(take ?? DefaultPageSize).Select(value => new EventSummary(value.Id, value.Title, value.Type,
                value.Priority.ToString(), value.Status.ToString(), value.OccurredAtUtc, value.ReceivedAtUtc, value.UpdatedAtUtc,
                Convert.ToBase64String(value.RowVersion))).ToArrayAsync(cancellationToken);
        return TypedResults.Ok(new EventPage(items, skip ?? 0, take ?? DefaultPageSize, await database.Events.LongCountAsync(cancellationToken)));
    }

    private static async Task<Results<Ok<EventDetail>, NotFound>> DetailAsync(Guid id, AppDbContext database, CancellationToken cancellationToken)
    {
        var value = await database.Events.AsNoTracking().SingleOrDefaultAsync(value => value.Id == id, cancellationToken);
        return value is null ? TypedResults.NotFound() : TypedResults.Ok(new EventDetail(Summary(value), value.SourceId,
            value.ExternalEventId, value.Description, value.LocationLabel, value.Latitude, value.Longitude));
    }

    private static async Task<Results<Ok<HistoryPage>, NotFound, BadRequest>> HistoryAsync(Guid id, AppDbContext database,
        int? skip, int? take, CancellationToken cancellationToken)
    {
        if (!ValidPage(skip, take)) return TypedResults.BadRequest();
        if (!await database.Events.AnyAsync(value => value.Id == id, cancellationToken)) return TypedResults.NotFound();
        var history = database.EventHistory.AsNoTracking().Where(value => value.EventId == id);
        var items = await history.OrderBy(value => value.CreatedAtUtc).ThenBy(value => value.Id).Skip(skip ?? 0).Take(take ?? DefaultPageSize)
            .Select(value => new HistoryEntry(value.Id, value.Action.ToString(), value.OldStatus == null ? null : value.OldStatus.ToString(),
                value.NewStatus.ToString(), value.ActorType.ToString(), value.ActorId, value.CreatedAtUtc)).ToArrayAsync(cancellationToken);
        return TypedResults.Ok(new HistoryPage(items, skip ?? 0, take ?? DefaultPageSize, await history.LongCountAsync(cancellationToken)));
    }

    private static async Task<Results<Ok<InboxPage>, BadRequest>> InboxAsync(HttpContext context, AppDbContext database,
        int? skip, int? take, CancellationToken cancellationToken)
    {
        if (!ValidPage(skip, take)) return TypedResults.BadRequest();
        var user = context.User.GetClaim(OpenIddictConstants.Claims.Subject)!;
        var query = database.UserNotifications.AsNoTracking().Where(value => value.UserId == user);
        var items = await query.OrderByDescending(value => value.CreatedAtUtc).ThenByDescending(value => value.Id)
            .Skip(skip ?? 0).Take(take ?? DefaultPageSize).Select(value => new InboxItem(value.Id, value.EventId, value.Kind.ToString(),
                value.Title, value.Message, value.CreatedAtUtc)).ToArrayAsync(cancellationToken);
        return TypedResults.Ok(new InboxPage(items, skip ?? 0, take ?? DefaultPageSize, await query.LongCountAsync(cancellationToken)));
    }
}
