using System.Security.Claims;
using Carter;
using FieldEventManagement.Agent.Authentication;
using FieldEventManagement.Agent.Ingestion;
using FieldEventManagement.Agent.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FieldEventManagement.Agent.Operations;

public sealed class QueueOperationsEndpoints : ICarterModule
{
    private const int PageSize = 100;

    public void AddRoutes(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/operations/queue").RequireAuthorization(OperatorAuthentication.PolicyName)
            .RequireRateLimiting(AgentAuthenticationRegistration.SourceRateLimitPolicy);
        group.MapGet("/summary", async (QueueCapacity capacity, AgentDbContext database, CancellationToken cancellationToken) =>
        {
            var measurement = await capacity.MeasureAsync(1, cancellationToken);
            var statuses = await database.QueuedEvents.AsNoTracking().GroupBy(value => value.Status)
                .Select(group => new { Status = group.Key, Count = group.LongCount(), PayloadBytes = group.Sum(value => value.PayloadBytes) })
                .ToListAsync(cancellationToken);
            return Results.Ok(new { measurement, statuses });
        });
        group.MapGet("/dead-letters", async (AgentDbContext database, int? skip, CancellationToken cancellationToken) =>
        {
            if (skip < 0) return Results.BadRequest();
            var items = await database.QueuedEvents.AsNoTracking().Where(value => value.Status == QueueStatus.DeadLetter)
                .OrderBy(value => value.AcceptedAtUtc).ThenBy(value => value.MessageId).Skip(skip ?? 0).Take(PageSize)
                .Select(value => new { value.MessageId, value.SourceId, value.Attempts, value.AcceptedAtUtc, value.LastErrorCode })
                .ToListAsync(cancellationToken);
            return Results.Ok(items);
        });
        group.MapPost("/{id:guid}/replay", async (Guid id, HttpContext context, QueueMaintenance maintenance, CancellationToken cancellationToken) =>
            await maintenance.ReplayAsync(id, context.User.FindFirstValue(ClaimTypes.NameIdentifier)!, cancellationToken)
                ? Results.NoContent() : Results.Conflict());
    }
}
