using System.Diagnostics;
using Carter;
using FieldEventManagement.Agent.Configuration;
using FieldEventManagement.Agent.Health;
using FieldEventManagement.Agent.Infrastructure;
using FieldEventManagement.Agent.Persistence;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpLogging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);
builder.Logging.Configure(options => options.ActivityTrackingOptions = ActivityTrackingOptions.TraceId | ActivityTrackingOptions.SpanId | ActivityTrackingOptions.ParentId);
builder.Services.AddHttpLogging(options =>
{
    options.LoggingFields = HttpLoggingFields.RequestMethod | HttpLoggingFields.ResponseStatusCode | HttpLoggingFields.Duration;
    options.CombineLogs = true;
});
builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
    context.ProblemDetails.Extensions["correlationId"] = Activity.Current?.TraceId.ToString() ?? context.HttpContext.TraceIdentifier);
builder.Services.AddExceptionHandler<UnexpectedExceptionHandler>();
builder.Services.AddCarter();
builder.Services.AddOptions<DeliveryOptions>().BindConfiguration(DeliveryOptions.SectionName)
    .ValidateOnStart();
builder.Services.AddSingleton<IValidateOptions<DeliveryOptions>, DeliveryOptionsValidator>();
builder.Services.AddDbContext<AgentDbContext>(options => options.UseSqlite(
    builder.Configuration.GetConnectionString("AgentDatabase")
        ?? throw new InvalidOperationException("ConnectionStrings:AgentDatabase is required.")));
builder.Services.AddHostedService<AgentDatabaseInitializer>();
builder.Services.AddHttpClient<BackendConnectivityHealthCheck>((services, client) =>
{
    var settings = services.GetRequiredService<IOptions<DeliveryOptions>>().Value;
    client.BaseAddress = new Uri(settings.BackendUrl);
    client.Timeout = settings.Timeout;
});
builder.Services.AddHealthChecks()
    .AddCheck<DurableIngestionHealthCheck>("durable-ingestion", tags: ["ready"])
    .AddCheck<BackendConnectivityHealthCheck>("backend", tags: ["dependency"]);

var app = builder.Build();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseHttpLogging();
app.UseHttpsRedirection();
app.MapCarter();
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") });
if (app.Environment.IsDevelopment())
{
    app.MapHealthChecks("/health/dependencies", new HealthCheckOptions { Predicate = check => check.Tags.Contains("dependency") });
    app.MapHealthChecks("/health/diagnostics", new HealthCheckOptions
    {
        ResponseWriter = (context, report) => context.Response.WriteAsJsonAsync(new
        {
            status = report.Status.ToString(),
            checks = report.Entries.ToDictionary(entry => entry.Key, entry => new
            {
                status = entry.Value.Status.ToString(),
                entry.Value.Description,
                entry.Value.Data
            })
        }, context.RequestAborted)
    });
}
app.Run();

public partial class Program;
