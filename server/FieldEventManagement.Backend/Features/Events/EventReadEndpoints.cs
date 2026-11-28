using Carter;
using FieldEventManagement.Backend.Authentication;
using FieldEventManagement.Backend.Domain.Events;
using FieldEventManagement.Backend.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using OpenIddict.Abstractions;

namespace FieldEventManagement.Backend.Features.Events;

public sealed class EventReadEndpoints : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/events").WithTags("Events").RequireAuthorization(AuthPolicies.Human)
            .ProducesProblem(StatusCodes.Status401Unauthorized).ProducesProblem(StatusCodes.Status403Forbidden);
        group.MapGet("", ListAsync).WithName("ListEvents").ProducesProblem(StatusCodes.Status400BadRequest);
        group.MapGet("/summary", SummaryAsync).WithName("GetEventSummary").RequireAuthorization(AuthPolicies.Dispatcher);
        group.MapGet("/{id:guid}", DetailAsync).WithName("GetEvent").ProducesProblem(StatusCodes.Status404NotFound);
        group.MapGet("/{id:guid}/history", HistoryAsync).WithName("GetEventHistory").ProducesProblem(StatusCodes.Status404NotFound);
        group.MapGet("/{id:guid}/comments", CommentsAsync).WithName("GetEventComments").ProducesProblem(StatusCodes.Status404NotFound);
        app.MapGet("/api/v1/notifications", InboxAsync).WithTags("Notifications").WithName("ListNotifications")
            .RequireAuthorization(AuthPolicies.Human);
    }
    internal static EventActor Actor(HttpContext context) => new(context.User.GetClaim(OpenIddictConstants.Claims.Subject)!,
        context.User.IsInRole("Dispatcher") ? ActorRole.Dispatcher : ActorRole.Technician, true);
    private static async Task<Results<Ok<EventPage>, BadRequest>> ListAsync(HttpContext context, AppDbContext database,
        [AsParameters] EventQuery filter, CancellationToken cancellationToken)
    {
        if (!EventQueries.Valid(filter)) return TypedResults.BadRequest();
        var actor = Actor(context);
        var query = EventQueries.Filter(EventQueries.Authorized(database, actor), filter);
        var rows = await EventQueries.Order(query, filter).Skip(filter.Skip ?? 0).Take(filter.Take ?? EventQueries.DefaultPageSize)
            .Select(value => new
            {
                value.Id,
                value.Title,
                value.Type,
                value.Priority,
                value.Status,
                value.OccurredAtUtc,
                value.ReceivedAtUtc,
                value.UpdatedAtUtc,
                value.RowVersion,
                value.AssignedTechnicianId
            }).ToArrayAsync(cancellationToken);
        return TypedResults.Ok(new EventPage(rows.Select(value => new EventSummary(value.Id, value.Title, value.Type, value.Priority.ToString(), value.Status.ToString(),
            value.OccurredAtUtc, value.ReceivedAtUtc, value.UpdatedAtUtc, Convert.ToBase64String(value.RowVersion), value.AssignedTechnicianId,
            FieldEvent.AllowedActions(value.Status, value.AssignedTechnicianId, actor))).ToArray(), filter.Skip ?? 0,
            filter.Take ?? EventQueries.DefaultPageSize, await query.LongCountAsync(cancellationToken)));
    }
    private static async Task<Results<Ok<SummaryCounts>, BadRequest>> SummaryAsync(HttpContext context, AppDbContext database,
        TimeProvider clock, [AsParameters] EventQuery filter, CancellationToken cancellationToken)
    {
        if (!EventQueries.Valid(filter)) return TypedResults.BadRequest();
        var now = clock.GetUtcNow();
        var query = EventQueries.Filter(EventQueries.Authorized(database, Actor(context)), filter);
        var summary = await query.GroupBy(_ => 1).Select(group => new SummaryCounts(group.LongCount(),
            group.LongCount(value => value.Status != EventStatus.Closed && value.Status != EventStatus.Cancelled),
            group.LongCount(value => value.Status == EventStatus.New), group.LongCount(value => value.Status == EventStatus.Assigned),
            group.LongCount(value => value.Status == EventStatus.InProgress), group.LongCount(value => value.Status == EventStatus.Waiting),
            group.LongCount(value => value.Status == EventStatus.Closed), group.LongCount(value => value.Status == EventStatus.Cancelled),
            group.LongCount(value => value.Priority == EventPriority.Low), group.LongCount(value => value.Priority == EventPriority.Normal),
            group.LongCount(value => value.Priority == EventPriority.High), group.LongCount(value => value.Priority == EventPriority.Critical), now))
            .SingleOrDefaultAsync(cancellationToken);
        return TypedResults.Ok(summary ?? new SummaryCounts(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, now));
    }
    private static async Task<Results<Ok<EventDetail>, NotFound>> DetailAsync(Guid id, HttpContext context, AppDbContext database, CancellationToken cancellationToken)
    {
        var actor = Actor(context);
        var value = await EventQueries.Authorized(database, actor).SingleOrDefaultAsync(value => value.Id == id, cancellationToken);
        return value is null ? TypedResults.NotFound() : TypedResults.Ok(new EventDetail(EventQueries.Summary(value, actor), value.SourceId,
            value.ExternalEventId, value.Description, value.LocationLabel, value.Latitude, value.Longitude));
    }
    private static async Task<Results<Ok<HistoryPage>, NotFound, BadRequest>> HistoryAsync(Guid id, HttpContext context, AppDbContext database,
        int? skip, int? take, CancellationToken cancellationToken)
    {
        if (!EventQueries.ValidPage(skip, take)) return TypedResults.BadRequest();
        var query = from entry in database.EventHistory.AsNoTracking()
                    join value in EventQueries.Authorized(database, Actor(context)) on entry.EventId equals value.Id
                    where value.Id == id
                    select entry;
        if (!await EventQueries.Authorized(database, Actor(context)).AnyAsync(value => value.Id == id, cancellationToken)) return TypedResults.NotFound();
        var items = await query.OrderBy(value => value.CreatedAtUtc).ThenBy(value => value.Id).Skip(skip ?? 0).Take(take ?? EventQueries.DefaultPageSize)
            .Select(value => new HistoryEntry(value.Id, value.Action.ToString(), value.OldStatus == null ? null : value.OldStatus.ToString(),
                value.NewStatus.ToString(), value.ActorType.ToString(), value.ActorId, value.CreatedAtUtc, value.OldTechnicianId,
                value.NewTechnicianId, value.OldPriority == null ? null : value.OldPriority.ToString(), value.NewPriority.ToString(), value.Reason, database.Users.Where(user => user.Id == value.ActorId).Select(user => user.UserName).FirstOrDefault() ?? value.ActorId)).ToArrayAsync(cancellationToken);
        return TypedResults.Ok(new HistoryPage(items, skip ?? 0, take ?? EventQueries.DefaultPageSize, await query.LongCountAsync(cancellationToken)));
    }
    private static async Task<Results<Ok<CommentPage>, NotFound, BadRequest>> CommentsAsync(Guid id, HttpContext context, AppDbContext database,
        int? skip, int? take, CancellationToken cancellationToken)
    {
        if (!EventQueries.ValidPage(skip, take)) return TypedResults.BadRequest();
        var authorized = EventQueries.Authorized(database, Actor(context));
        if (!await authorized.AnyAsync(value => value.Id == id, cancellationToken)) return TypedResults.NotFound();
        var query = from comment in database.EventComments.AsNoTracking() join value in authorized on comment.EventId equals value.Id where value.Id == id select comment;
        var items = await query.OrderBy(value => value.CreatedAtUtc).ThenBy(value => value.Id).Skip(skip ?? 0).Take(take ?? EventQueries.DefaultPageSize)
            .Select(value => new CommentSummary(value.Id, value.AuthorUserId, value.Text, value.CreatedAtUtc, database.Users.Where(user => user.Id == value.AuthorUserId).Select(user => user.UserName).FirstOrDefault() ?? value.AuthorUserId)).ToArrayAsync(cancellationToken);
        return TypedResults.Ok(new CommentPage(items, skip ?? 0, take ?? EventQueries.DefaultPageSize, await query.LongCountAsync(cancellationToken)));
    }
    private static async Task<Results<Ok<InboxPage>, BadRequest>> InboxAsync(HttpContext context, AppDbContext database,
        int? skip, int? take, CancellationToken cancellationToken)
    {
        if (!EventQueries.ValidPage(skip, take)) return TypedResults.BadRequest();
        var user = context.User.GetClaim(OpenIddictConstants.Claims.Subject)!;
        var query = database.UserNotifications.AsNoTracking().Where(value => value.UserId == user);
        var items = await query.OrderByDescending(value => value.CreatedAtUtc).ThenByDescending(value => value.Id)
            .Skip(skip ?? 0).Take(take ?? EventQueries.DefaultPageSize).Select(value => new InboxItem(value.Id,
                context.User.IsInRole("Dispatcher") || database.Events.Any(item => item.Id == value.EventId && item.AssignedTechnicianId == user) ? value.EventId : null, value.Kind.ToString(),
                value.Title, value.Message, value.CreatedAtUtc, value.ReadAtUtc, value.AcknowledgedAtUtc,
                database.OutboxMessages.Any(work => work.NotificationId == value.Id && work.AcknowledgementEligibleAtUtc != null))).ToArrayAsync(cancellationToken);
        return TypedResults.Ok(new InboxPage(items, skip ?? 0, take ?? EventQueries.DefaultPageSize, await query.LongCountAsync(cancellationToken)));
    }
}
