using System.Diagnostics;
using Carter;
using FieldEventManagement.Agent.Authentication;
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
builder.AddAgentAuthentication();
builder.AddDurableQueue();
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
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();
app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/api/v1/source"))
    {
        var maximum = context.RequestServices.GetRequiredService<IOptions<DeliveryOptions>>().Value.MaxBodyBytes;
        if (context.Request.ContentLength > maximum)
        {
            context.Response.StatusCode = StatusCodes.Status413PayloadTooLarge;
            return;
        }
        var feature = context.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpMaxRequestBodySizeFeature>();
        if (feature is { IsReadOnly: false }) feature.MaxRequestBodySize = maximum;
    }
    await next(context);
});
app.MapPost("/api/v1/source/auth", async (HttpContext context) =>
{
    await context.Request.Body.CopyToAsync(Stream.Null, context.RequestAborted);
    return Results.Ok(new { sourceId = context.User.FindFirst(SourceKeyAuthenticationHandler.SourceClaim)!.Value });
}).RequireAuthorization().RequireRateLimiting("sources");
app.MapCarter();
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") }).AllowAnonymous();
if (app.Environment.IsDevelopment())
{
    app.MapHealthChecks("/health/dependencies", new HealthCheckOptions { Predicate = check => check.Tags.Contains("dependency") }).AllowAnonymous();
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
    }).AllowAnonymous();
}
app.MapFallback(() => Results.NotFound()).AllowAnonymous();
app.Run();

public partial class Program;
