using Carter;

namespace FieldEventManagement.Backend.Features.Health;

public sealed class HealthEndpoints : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        app.MapGet("/health/live", () => TypedResults.Ok(new { status = "alive", service = "FieldEventManagement.Backend" }))
            .WithName("BackendLiveness").AllowAnonymous();
    }
}
