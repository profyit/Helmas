using Carter;

namespace FieldEventManagement.Agent.Sources.Rest;

public sealed class HealthEndpoints : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapGet("/health/live", () => TypedResults.Ok(new { status = "alive", service = "FieldEventManagement.Agent" }))
            .WithName("AgentLiveness");
        app.MapGet("/health/ready", () => TypedResults.Problem(
            statusCode: StatusCodes.Status503ServiceUnavailable,
            title: "Durable ingestion is not initialized."));
    }
}
