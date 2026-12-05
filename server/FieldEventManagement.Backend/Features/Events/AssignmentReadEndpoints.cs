using Carter;
using FieldEventManagement.Backend.Authentication;
using FieldEventManagement.Backend.Domain.Events;
using FieldEventManagement.Backend.Features.Realtime;
using FieldEventManagement.Backend.Persistence;
using FieldEventManagement.Backend.Persistence.Entities;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using OpenIddict.Abstractions;

namespace FieldEventManagement.Backend.Features.Events;

public sealed class AssignmentReadEndpoints : ICarterModule
{
    private static readonly EventAction[] DispatcherRequestActions = [EventAction.RequestApproved, EventAction.RequestRejected];
    private static readonly EventAction[] TechnicianRequestActions = [EventAction.RequestWithdrawn];
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/available-events", AvailableAsync).WithName("ListAvailableEvents").WithTags("Assignments").RequireAuthorization(AuthPolicies.Technician);
        app.MapGet("/api/v1/technicians", TechniciansAsync).WithName("ListTechnicians").WithTags("Assignments").RequireAuthorization(AuthPolicies.Dispatcher);
        app.MapGet("/api/v1/assignment-requests", RequestsAsync).WithName("ListAssignmentRequests").WithTags("Assignments").RequireAuthorization(AuthPolicies.Human);
    }
    private static async Task<Results<Ok<AvailablePage>, BadRequest>> AvailableAsync(HttpContext context, AppDbContext database, int? skip, int? take, string? search, CancellationToken cancellationToken)
    {
        if (!EventQueries.ValidPage(skip, take) || !ValidSearch(search)) return TypedResults.BadRequest();
        var query = database.Events.AsNoTracking().Where(value => value.Status == EventStatus.New && value.AssignedTechnicianId == null);
        if (!string.IsNullOrEmpty(search)) query = query.Where(value => value.Title.Contains(search));
        var subject = context.User.GetClaim(OpenIddictConstants.Claims.Subject)!;
        var rows = await query.OrderByDescending(value => value.Priority).ThenBy(value => value.ReceivedAtUtc).ThenBy(value => value.Id)
            .Skip(skip ?? 0).Take(take ?? EventQueries.DefaultPageSize).Select(value => new
            {
                value.Id,
                value.Title,
                value.Type,
                value.Priority,
                value.RowVersion,
                Pending = database.AssignmentRequests.Any(request => request.EventId == value.Id && request.TechnicianId == subject
                    && request.Status == AssignmentRequestStatus.Pending)
            }).ToArrayAsync(cancellationToken);
        var items = rows.Select(value => new AvailableEvent(value.Id, value.Title, value.Type, value.Priority,
            Convert.ToBase64String(value.RowVersion), value.Pending ? [] : [EventAction.RequestCreated])).ToArray();
        return TypedResults.Ok(new AvailablePage(items, skip ?? 0, take ?? EventQueries.DefaultPageSize, await query.LongCountAsync(cancellationToken)));
    }
    private static async Task<Results<Ok<TechnicianPage>, BadRequest>> TechniciansAsync(AppDbContext database, PresencePublisher presence, int? skip, int? take, CancellationToken cancellationToken)
    {
        if (!EventQueries.ValidPage(skip, take)) return TypedResults.BadRequest();
        var query = (from user in database.Users.AsNoTracking()
                     join membership in database.UserRoles on user.Id equals membership.UserId
                     join role in database.Roles on membership.RoleId equals role.Id
                     where user.IsEnabled && role.NormalizedName == IdentityRoles.Normalized.Technician
                     select user).Distinct();
        var rows = await query.OrderBy(user => user.UserName).ThenBy(user => user.Id).Skip(skip ?? 0).Take(take ?? EventQueries.DefaultPageSize)
            .Select(user => new TechnicianSummary(user.Id, user.UserName!, database.Events.LongCount(value => value.AssignedTechnicianId == user.Id
                && value.Status != EventStatus.Closed && value.Status != EventStatus.Cancelled), false)).ToArrayAsync(cancellationToken);
        var onlineUsers = await presence.OnlineUsersAsync(cancellationToken);
        var items = rows.Select(value => value with { Online = onlineUsers.Contains(value.Id) }).ToArray();
        return TypedResults.Ok(new TechnicianPage(items, skip ?? 0, take ?? EventQueries.DefaultPageSize, await query.LongCountAsync(cancellationToken)));
    }
    private static async Task<Results<Ok<RequestPage>, BadRequest>> RequestsAsync(HttpContext context, AppDbContext database,
        int? skip, int? take, Guid? eventId, AssignmentRequestStatus? status, CancellationToken cancellationToken)
    {
        if (!EventQueries.ValidPage(skip, take) || !EventQueries.Defined(status)) return TypedResults.BadRequest();
        var dispatcher = context.User.IsInRole(IdentityRoles.Dispatcher);
        var subject = context.User.GetClaim(OpenIddictConstants.Claims.Subject)!;
        var query = database.AssignmentRequests.AsNoTracking().Where(value => dispatcher || value.TechnicianId == subject);
        query = FilterRequests(query, eventId, status);
        var projection = from request in query
                         join value in database.Events on request.EventId equals value.Id
                         join user in database.Users on request.TechnicianId equals user.Id
                         select new
                         {
                             request.Id,
                             EventId = value.Id,
                             EventTitle = value.Title,
                             request.TechnicianId,
                             TechnicianName = user.UserName!,
                             request.Status,
                             request.RequestedAtUtc,
                             request.DecidedAtUtc,
                             request.RowVersion,
                             EventVersion = value.RowVersion
                         };
        var rows = await projection.OrderByDescending(value => value.RequestedAtUtc).ThenByDescending(value => value.Id)
            .Skip(skip ?? 0).Take(take ?? EventQueries.DefaultPageSize).ToArrayAsync(cancellationToken);
        var items = rows.Select(value => new RequestSummary(value.Id, value.EventId, value.EventTitle, value.TechnicianId,
            value.TechnicianName, value.Status, value.RequestedAtUtc, value.DecidedAtUtc,
            Convert.ToBase64String(value.RowVersion), Convert.ToBase64String(value.EventVersion), value.Status == AssignmentRequestStatus.Pending
                ? dispatcher ? DispatcherRequestActions : TechnicianRequestActions : [])).ToArray();
        return TypedResults.Ok(new RequestPage(items, skip ?? 0, take ?? EventQueries.DefaultPageSize, await query.LongCountAsync(cancellationToken)));
    }

    private static bool ValidSearch(string? search) => search is null || search.Length <= FieldEventManagement.Contracts.IngestionLimits.Title;

    private static IQueryable<AssignmentRequest> FilterRequests(IQueryable<AssignmentRequest> query, Guid? eventId, AssignmentRequestStatus? status)
    {
        if (eventId is { } filter) query = query.Where(value => value.EventId == filter);
        if (status is { } requested) query = query.Where(value => value.Status == requested);
        return query;
    }
}
