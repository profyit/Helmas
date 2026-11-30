using Carter;
using FieldEventManagement.Backend.Authentication;
using FieldEventManagement.Backend.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using OpenIddict.Abstractions;

namespace FieldEventManagement.Backend.Features.Events;

/// <summary>
/// The notification inbox in one place: listing, acknowledgement and read markers.
/// Push subscription management stays in the Push slice.
/// </summary>
public sealed class NotificationEndpoints : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/notifications", ListAsync).WithTags("Notifications").WithName("ListNotifications")
            .RequireAuthorization(AuthPolicies.Human);
        app.MapPost("/api/v1/notifications/{id:guid}/ack", AcknowledgeAsync).WithTags("Notifications").WithName("AcknowledgeNotification")
            .RequireAuthorization(AuthPolicies.Human)
            .ProducesProblem(StatusCodes.Status401Unauthorized).ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status409Conflict);
        app.MapPost("/api/v1/notifications/{id:guid}/read", MarkReadAsync).WithTags("Notifications").WithName("MarkNotificationRead")
            .RequireAuthorization(AuthPolicies.Human)
            .ProducesProblem(StatusCodes.Status401Unauthorized).ProducesProblem(StatusCodes.Status404NotFound);
    }
    private static async Task<Results<Ok<InboxPage>, BadRequest>> ListAsync(HttpContext context, AppDbContext database,
        int? skip, int? take, CancellationToken cancellationToken)
    {
        if (!EventQueries.ValidPage(skip, take)) return TypedResults.BadRequest();
        var user = context.User.GetClaim(OpenIddictConstants.Claims.Subject)!;
        var query = database.UserNotifications.AsNoTracking().Where(value => value.UserId == user);
        var items = await query.OrderByDescending(value => value.CreatedAtUtc).ThenByDescending(value => value.Id)
            .Skip(skip ?? 0).Take(take ?? EventQueries.DefaultPageSize).Select(value => new InboxItem(value.Id,
                context.User.IsInRole(IdentityRoles.Dispatcher) || database.Events.Any(item => item.Id == value.EventId && item.AssignedTechnicianId == user) ? value.EventId : null, value.Kind,
                value.Title, value.Message, value.CreatedAtUtc, value.ReadAtUtc, value.AcknowledgedAtUtc,
                database.OutboxMessages.Any(work => work.NotificationId == value.Id && work.AcknowledgementEligibleAtUtc != null))).ToArrayAsync(cancellationToken);
        return TypedResults.Ok(new InboxPage(items, skip ?? 0, take ?? EventQueries.DefaultPageSize, await query.LongCountAsync(cancellationToken)));
    }
    private static async Task<Results<NoContent, NotFound, Conflict>> AcknowledgeAsync(Guid id, HttpContext context,
        NotificationAcknowledgements acknowledgements, CancellationToken cancellationToken) =>
        await acknowledgements.AcknowledgeAsync(id, context.User.GetClaim(OpenIddictConstants.Claims.Subject)!, cancellationToken) switch
        { AcknowledgementResult.Accepted => TypedResults.NoContent(), AcknowledgementResult.NotFound => TypedResults.NotFound(), _ => TypedResults.Conflict() };
    private static async Task<Results<NoContent, NotFound>> MarkReadAsync(Guid id, HttpContext context, AppDbContext database, TimeProvider clock, CancellationToken cancellationToken)
    {
        var query = database.UserNotifications.Where(value => value.Id == id && value.UserId == context.User.GetClaim(OpenIddictConstants.Claims.Subject));
        if (!await query.AnyAsync(cancellationToken)) return TypedResults.NotFound();
        await query.Where(value => value.ReadAtUtc == null).ExecuteUpdateAsync(setters => setters.SetProperty(value => value.ReadAtUtc, clock.GetUtcNow()), cancellationToken);
        return TypedResults.NoContent();
    }
}
