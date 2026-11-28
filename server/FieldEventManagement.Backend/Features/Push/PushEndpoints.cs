using Carter;
using FieldEventManagement.Backend.Authentication;
using FieldEventManagement.Backend.Features.Realtime;
using FieldEventManagement.Backend.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OpenIddict.Abstractions;

namespace FieldEventManagement.Backend.Features.Push;

public sealed record PushConfiguration(bool Enabled, string PublicKey);
public sealed class PushEndpoints : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/push").WithTags("Push").RequireAuthorization(AuthPolicies.Human)
            .ProducesProblem(StatusCodes.Status401Unauthorized).ProducesProblem(StatusCodes.Status403Forbidden);
        group.MapGet("/configuration", (IOptions<PushOptions> options) => TypedResults.Ok(new PushConfiguration(options.Value.Enabled,
            options.Value.Enabled ? options.Value.PublicKey : ""))).WithName("GetPushConfiguration");
        group.MapGet("/subscriptions", ListAsync).WithName("ListPushSubscriptions");
        group.MapPost("/subscriptions", EnrollAsync).WithName("EnrollPushSubscription")
            .ProducesProblem(StatusCodes.Status400BadRequest).ProducesProblem(StatusCodes.Status409Conflict).ProducesProblem(StatusCodes.Status503ServiceUnavailable);
        group.MapDelete("/subscriptions/{id:guid}", RevokeAsync).WithName("RevokePushSubscription");
        app.MapPost("/api/v1/notifications/{id:guid}/ack", AckAsync).WithTags("Notifications").WithName("AcknowledgeNotification").RequireAuthorization(AuthPolicies.Human)
            .ProducesProblem(StatusCodes.Status401Unauthorized).ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status409Conflict);
        app.MapPost("/api/v1/notifications/{id:guid}/read", ReadAsync).WithTags("Notifications").WithName("MarkNotificationRead").RequireAuthorization(AuthPolicies.Human)
            .ProducesProblem(StatusCodes.Status401Unauthorized).ProducesProblem(StatusCodes.Status404NotFound);
    }
    private static async Task<Ok<PushSubscriptionView[]>> ListAsync(HttpContext context, AppDbContext database, CancellationToken cancellationToken)
    {
        var user = context.User.GetClaim(OpenIddictConstants.Claims.Subject)!; var session = context.User.GetAuthorizationId();
        var rows = await database.PushSubscriptions.AsNoTracking().Where(value => value.UserId == user && value.IsEnabled)
            .OrderByDescending(value => value.UpdatedAtUtc).ThenBy(value => value.Id).Take(PushOptions.SubscriptionLimit)
            .Select(value => new PushSubscriptionView(value.Id, value.DeviceId, value.EndpointHash,
                database.PushSessionBindings.Any(binding => binding.SubscriptionId == value.Id && binding.SessionId == session && binding.RevokedAtUtc == null)))
            .ToArrayAsync(cancellationToken);
        return TypedResults.Ok(rows);
    }
    private static async Task<Results<Ok<PushSubscriptionView>, ProblemHttpResult>> EnrollAsync(PushEnrollment input,
        HttpContext context, HumanSessions sessions, PushSubscriptions subscriptions, CancellationToken cancellationToken)
    {
        var session = await sessions.FindEligibleAsync(context.User, cancellationToken);
        if (session is null) return TypedResults.Problem(statusCode: StatusCodes.Status403Forbidden);
        var result = await subscriptions.EnrollAsync(session, input, cancellationToken);
        return result.Subscription is { } value ? TypedResults.Ok(value) : TypedResults.Problem(statusCode: result.Outcome switch
        { EnrollmentOutcome.Conflict => StatusCodes.Status409Conflict, EnrollmentOutcome.Disabled => StatusCodes.Status503ServiceUnavailable, _ => StatusCodes.Status400BadRequest },
            title: "Push enrollment is unavailable or the subscription cannot be used for this account.");
    }
    private static async Task<Results<Ok<PushRevocation>, NotFound, ForbidHttpResult>> RevokeAsync(Guid id, HttpContext context,
        HumanSessions sessions, PushSubscriptions subscriptions, CancellationToken cancellationToken)
    {
        var session = await sessions.FindEligibleAsync(context.User, cancellationToken);
        if (session is null) return TypedResults.Forbid();
        var result = await subscriptions.RevokeAsync(session, id, cancellationToken);
        return result is null ? TypedResults.NotFound() : TypedResults.Ok(result);
    }
    private static async Task<Results<NoContent, NotFound, Conflict>> AckAsync(Guid id, HttpContext context,
        NotificationAcknowledgements acknowledgements, CancellationToken cancellationToken) =>
        await acknowledgements.AcknowledgeAsync(id, context.User.GetClaim(OpenIddictConstants.Claims.Subject)!, cancellationToken) switch
        { AcknowledgementResult.Accepted => TypedResults.NoContent(), AcknowledgementResult.NotFound => TypedResults.NotFound(), _ => TypedResults.Conflict() };
    private static async Task<Results<NoContent, NotFound>> ReadAsync(Guid id, HttpContext context, AppDbContext database, TimeProvider clock, CancellationToken cancellationToken)
    {
        var query = database.UserNotifications.Where(value => value.Id == id && value.UserId == context.User.GetClaim(OpenIddictConstants.Claims.Subject));
        if (!await query.AnyAsync(cancellationToken)) return TypedResults.NotFound();
        await query.Where(value => value.ReadAtUtc == null).ExecuteUpdateAsync(setters => setters.SetProperty(value => value.ReadAtUtc, clock.GetUtcNow()), cancellationToken);
        return TypedResults.NoContent();
    }
}
