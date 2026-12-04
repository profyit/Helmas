using System.Diagnostics;
using Carter;
using FieldEventManagement.Backend.Authentication;
using FieldEventManagement.Backend.Features.Events;
using FieldEventManagement.Backend.Features.Ingestion;
using FieldEventManagement.Backend.Features.Outbox;
using FieldEventManagement.Backend.Features.Push;
using FieldEventManagement.Backend.Features.Realtime;
using FieldEventManagement.Backend.Features.Workflow;
using FieldEventManagement.Backend.Infrastructure;
using FieldEventManagement.Backend.Persistence;
using FieldEventManagement.Backend.Persistence.Entities;
using Microsoft.AspNetCore.HttpLogging;
using Microsoft.AspNetCore.Identity;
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
builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.Strict);
builder.Services.AddOpenApi(options =>
{
    options.OpenApiVersion = Microsoft.OpenApi.OpenApiSpecVersion.OpenApi3_0;
    options.AddSchemaTransformer<OpenApiEnumSchemaTransformer>();
});
builder.Services.AddGrpc();
builder.Services.AddGrpcHealthChecks();
builder.Services.AddOptions<BackendOptions>()
    .BindConfiguration(BackendOptions.SectionName)
    .ValidateOnStart();
builder.Services.AddSingleton<IValidateOptions<BackendOptions>, BackendOptionsValidator>();
builder.Services.AddDbContext<AppDbContext>((services, options) => options.UseSqlServer(
    services.GetRequiredService<IOptions<BackendOptions>>().Value.SqlConnectionString,
    sql => sql.EnableRetryOnFailure(services.GetRequiredService<IOptions<BackendOptions>>().Value.SqlRetryCount)).UseOpenIddict());
builder.AddApplicationAuthentication();
builder.Services.Configure<DemoOptions>(builder.Configuration.GetSection("Demo"));
builder.Services.AddScoped<DemoDataSeeder>();
builder.Services.AddHostedService<BackendDatabaseInitializer>();
// Each feature slice owns its own wiring; the host only composes the flows.
builder.Services.AddIngestionFlow();
builder.Services.AddWorkflowFlow();
builder.Services.AddEventFlow();
builder.Services.AddPushFlow();
builder.Services.AddOutboxFlow();
builder.Services.AddRealtimeFlow();
builder.Services.AddCors(options => options.AddDefaultPolicy(policy =>
{
    var settings = builder.Configuration.GetSection(BackendOptions.SectionName).Get<BackendOptions>();
    policy.WithOrigins(settings?.AllowedOrigins ?? []).AllowAnyHeader().AllowAnyMethod().AllowCredentials().WithExposedHeaders(PushSubscriptions.UnsubscribeAllowedHeader);
}));
builder.Services.AddHealthChecks().AddCheck<SqlConnectivityHealthCheck>("sql-server", tags: ["ready"]);

var app = builder.Build();
// Route prefixes shared by the middleware checks and endpoint registrations below.
const string HubPath = "/hubs/events";
const string ConnectPath = "/connect";
const string AccountPath = "/api/v1/account";
const string IngestionPath = "/api/v1/ingestion";
const string EventsPath = "/api/v1/events";
const string PushPath = "/api/v1/push";
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseHttpLogging();
app.UseHttpsRedirection();
app.Use(async (context, next) =>
{
    context.Response.Headers.CacheControl = "no-store";
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["Referrer-Policy"] = "no-referrer";
    context.Response.Headers.ContentSecurityPolicy = "default-src 'none'; form-action 'self'; frame-ancestors 'none'; base-uri 'none'";
    await next(context);
});
app.UseCors();
app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments(HubPath) && context.Request.Headers.TryGetValue("Origin", out var origin)
        && !context.RequestServices.GetRequiredService<IOptions<BackendOptions>>().Value.AllowedOrigins.Contains(origin.ToString(), StringComparer.Ordinal))
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return;
    }
    await next(context);
});
app.Use(async (context, next) =>
{
    var path = context.Request.Path;
    var limited = path.StartsWithSegments(IngestionPath) || path.StartsWithSegments(EventsPath);
    if (path.StartsWithSegments(ConnectPath) || path.StartsWithSegments(AccountPath) || limited || path.StartsWithSegments(PushPath))
    {
        var maximum = limited
            ? context.RequestServices.GetRequiredService<IOptions<IngestionOptions>>().Value.MaxBodyBytes
            : context.RequestServices.GetRequiredService<IOptions<FieldEventManagement.Backend.Authentication.AuthenticationOptions>>().Value.MaxRequestBodyBytes;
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
app.UseRequestTimeouts();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapGrpcHealthChecksService().RequireAuthorization(AuthPolicies.Machine);
app.MapGrpcService<IngestionGrpcService>();
app.MapHub<EventHub>(HubPath, options => options.CloseOnAuthenticationExpiration = true).RequireAuthorization(AuthPolicies.Human);
app.MapCarter();
app.MapHealthChecks("/health/ready").AllowAnonymous();
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
}
app.MapFallback(() => Results.NotFound()).AllowAnonymous();
app.Run();

public partial class Program;
