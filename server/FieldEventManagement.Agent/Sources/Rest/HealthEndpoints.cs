using Carter;

namespace FieldEventManagement.Agent.Sources.Rest;

public sealed class HealthEndpoints : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapGet("/health/live", () => TypedResults.Ok(new { status = "alive", service = "FieldEventManagement.Agent" }))
            .WithName("AgentLiveness").AllowAnonymous();
    }
}
