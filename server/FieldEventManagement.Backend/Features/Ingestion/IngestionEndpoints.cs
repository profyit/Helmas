using Carter;
using FieldEventManagement.Backend.Authentication;
using FieldEventManagement.Contracts;
using Microsoft.AspNetCore.Http.HttpResults;
using OpenIddict.Abstractions;

namespace FieldEventManagement.Backend.Features.Ingestion;

public sealed partial class IngestionEndpoints : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app) => app.MapPost("/api/v1/ingestion/events", SubmitAsync)
        .WithName("IngestEvent").WithTags("Ingestion").RequireAuthorization(AuthPolicies.Machine);

    private static async Task<Results<Ok<BackendReceipt>, Created<BackendReceipt>, ProblemHttpResult, ValidationProblem>> SubmitAsync(
        DeliveryEnvelope envelope, HttpContext context, EventIngestionService handler, ILogger<IngestionEndpoints> logger,
        CancellationToken cancellationToken)
    {
        var agent = context.User.GetClaim(OpenIddictConstants.Claims.Subject)!;
        var result = await handler.HandleAsync(envelope, agent, cancellationToken);
        if (result.Outcome is IngestionOutcome.Forbidden or IngestionOutcome.Conflict)
            LogIngestionRefused(logger, result.Outcome, agent);
        return result.Outcome switch
        {
            IngestionOutcome.Created => TypedResults.Created((string?)null, result.Receipt!),
            IngestionOutcome.AlreadyAccepted => TypedResults.Ok(result.Receipt!),
            IngestionOutcome.Invalid => TypedResults.ValidationProblem(result.Errors ?? new() { ["envelope"] = ["A valid versioned envelope and fingerprint are required."] }),
            IngestionOutcome.Forbidden => TypedResults.Problem(statusCode: StatusCodes.Status403Forbidden, title: "The Agent is not granted this source."),
            _ => TypedResults.Problem(statusCode: StatusCodes.Status409Conflict, title: "An ingestion identity has conflicting content.")
        };
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Ingestion {Outcome} for agent {AgentId}.")]
    private static partial void LogIngestionRefused(ILogger logger, IngestionOutcome outcome, string agentId);
}
