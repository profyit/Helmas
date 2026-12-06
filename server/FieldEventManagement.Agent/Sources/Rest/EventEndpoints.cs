using Carter;
using FieldEventManagement.Agent.Authentication;
using FieldEventManagement.Agent.Ingestion;
using FieldEventManagement.Agent.Persistence;
using FieldEventManagement.Contracts;
using Microsoft.EntityFrameworkCore;

namespace FieldEventManagement.Agent.Sources.Rest;

public sealed class EventEndpoints : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app) => app.MapPost("/api/v1/source/events", AdmitAsync)
        .RequireAuthorization().RequireRateLimiting(AgentAuthenticationRegistration.SourceRateLimitPolicy);

    private static async Task<IResult> AdmitAsync(SourceEventRequest request, HttpContext context,
        EventAdmission admission, CancellationToken cancellationToken)
    {
        var payload = new EventPayload
        {
            SourceId = context.User.FindFirst(SourceKeyAuthenticationHandler.SourceClaim)!.Value,
            SchemaVersion = request.SchemaVersion,
            ExternalEventId = request.ExternalEventId,
            Type = request.Type,
            Title = request.Title,
            Description = request.Description,
            LocationLabel = request.LocationLabel,
            Latitude = request.Latitude,
            Longitude = request.Longitude,
            Priority = request.Priority,
            OccurredAtUtc = request.OccurredAtUtc
        };
        var validation = await new EventPayloadValidator().ValidateAsync(payload, cancellationToken);
        if (!validation.IsValid) return Results.ValidationProblem(validation.ToDictionary());
        try
        {
            var result = await admission.AdmitAsync(payload, cancellationToken);
            return result.Disposition switch
            {
                AdmissionDisposition.Accepted => Results.Accepted(value: result.Receipt),
                AdmissionDisposition.Conflict => Results.Problem(statusCode: StatusCodes.Status409Conflict,
                    title: "The external event identity has already been used for a different payload."),
                _ => Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable,
                    title: "Durable admission is unavailable.", extensions: new Dictionary<string, object?> { ["reason"] = result.Reason })
            };
        }
        catch (Exception exception) when (AgentStorage.IsUnavailable(exception) || exception is UnauthorizedAccessException)
        {
            return Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Durable storage is unavailable.");
        }
    }
}
