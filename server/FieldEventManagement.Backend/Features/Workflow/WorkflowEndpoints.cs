using Carter;
using FieldEventManagement.Backend.Authentication;
using FieldEventManagement.Backend.Domain.Events;
using FieldEventManagement.Backend.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using OpenIddict.Abstractions;

namespace FieldEventManagement.Backend.Features.Workflow;

public sealed class WorkflowEndpoints : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app) => app.MapPost("/api/v1/events/{id:guid}/commands", ExecuteAsync)
        .WithName("SubmitEventCommand").WithTags("Workflow").RequireAuthorization(AuthPolicies.Human)
        .ProducesProblem(StatusCodes.Status401Unauthorized).ProducesProblem(StatusCodes.Status400BadRequest).ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status409Conflict);

    private static async Task<Results<Ok<CommandResponse>, ProblemHttpResult>> ExecuteAsync(Guid id, EventCommand command,
        HttpContext context, EventCommandService service, CancellationToken cancellationToken)
    {
        var role = context.User.IsInRole(IdentityRoles.Dispatcher) ? ActorRole.Dispatcher : ActorRole.Technician;
        if (!context.User.IsInRole(IdentityRoles.Dispatcher) && !context.User.IsInRole(IdentityRoles.Technician))
            return TypedResults.Problem(statusCode: StatusCodes.Status403Forbidden);
        var result = await service.ExecuteAsync(new CommandRequest(id,
            new(context.User.GetClaim(OpenIddictConstants.Claims.Subject)!, role, true), command), cancellationToken);
        if (result.Response is { } response) return TypedResults.Ok(response);
        return ProblemFor(result);
    }

    private static ProblemHttpResult ProblemFor(CommandResult result) => TypedResults.Problem(statusCode: result.Disposition switch
    {
        CommandDisposition.Invalid => StatusCodes.Status400BadRequest,
        CommandDisposition.Forbidden => StatusCodes.Status403Forbidden,
        CommandDisposition.NotFound => StatusCodes.Status404NotFound,
        _ => StatusCodes.Status409Conflict
    }, title: result.Error ?? "Event unavailable.", extensions: new Dictionary<string, object?> { ["code"] = "Workflow" + result.Disposition });
}
