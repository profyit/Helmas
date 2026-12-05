using FieldEventManagement.Agent.Configuration;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace FieldEventManagement.Agent.Health;

public static class HealthRegistration
{
    public static void MapAgentHealth(this WebApplication app)
    {
        app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") }).AllowAnonymous();
        if (!app.Environment.IsDevelopment()) return;
        app.MapHealthChecks("/health/dependencies", new HealthCheckOptions { Predicate = check => check.Tags.Contains("dependency") }).AllowAnonymous();
        app.MapHealthChecks("/health/diagnostics", new HealthCheckOptions { ResponseWriter = WriteDiagnosticsAsync }).AllowAnonymous();
    }

    private static Task WriteDiagnosticsAsync(HttpContext context, HealthReport report) => context.Response.WriteAsJsonAsync(new
    {
        status = report.Status.ToString(),
        checks = report.Entries.ToDictionary(entry => entry.Key, entry => new
        {
            status = entry.Value.Status.ToString(),
            entry.Value.Description,
            entry.Value.Data
        })
    }, context.RequestAborted);

    public static void AddAgentHealth(this WebApplicationBuilder builder)
    {
        builder.Services.AddHttpClient<BackendConnectivityHealthCheck>((services, client) =>
        {
            var settings = services.GetRequiredService<IOptions<DeliveryOptions>>().Value;
            client.BaseAddress = new Uri(settings.BackendUrl);
            client.Timeout = settings.Timeout;
        });
        builder.Services.AddHealthChecks()
            .AddCheck<DurableIngestionHealthCheck>("durable-ingestion", tags: ["ready"])
            .AddCheck<BackendConnectivityHealthCheck>("backend", tags: ["dependency"]);
    }
}
