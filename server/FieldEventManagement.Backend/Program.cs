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
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);
builder.AddRequestDiagnostics();
builder.AddTelemetry();
if (builder.Configuration.GetValue<bool>("Standalone:ServeClient")) builder.AddStandaloneProtection();
builder.Services.AddCarter();
builder.Services.AddApiContracts();
builder.Services.AddOptions<BackendOptions>()
    .BindConfiguration(BackendOptions.SectionName)
    .ValidateOnStart();
builder.Services.AddSingleton<IValidateOptions<BackendOptions>, BackendOptionsValidator>();
builder.Services.AddBackendStorage();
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
builder.AddBrowserAccess();
builder.Services.AddHealthChecks().AddCheck<SqlConnectivityHealthCheck>("sql-server", tags: ["ready"]);

var app = builder.Build();
var serveClient = builder.Configuration.GetValue<bool>("Standalone:ServeClient");
if (serveClient) app.UseStandaloneClientFiles();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseHttpLogging();
app.UseHttpsRedirection();
app.UseBrowserSecurityHeaders();
app.UseCors();
app.UseMiddleware<HubOriginMiddleware>();
app.UseMiddleware<BackendRequestLimitsMiddleware>();
app.UseRequestTimeouts();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapGrpcHealthChecksService().RequireAuthorization(AuthPolicies.Machine);
app.MapGrpcService<IngestionGrpcService>();
app.MapHub<EventHub>(HubOriginMiddleware.HubPath, options => options.CloseOnAuthenticationExpiration = true).RequireAuthorization(AuthPolicies.Human);
app.MapCarter();
app.MapHealthChecks("/health/ready").AllowAnonymous();
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
}
if (serveClient) app.MapStandaloneClient();
else app.MapFallback(() => Results.NotFound()).AllowAnonymous();
app.Run();

public partial class Program;
