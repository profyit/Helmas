using Carter;
using FieldEventManagement.Agent.Authentication;
using FieldEventManagement.Agent.Configuration;
using FieldEventManagement.Agent.Health;
using FieldEventManagement.Agent.Infrastructure;
using FieldEventManagement.Agent.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);
builder.AddRequestDiagnostics();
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
builder.AddAgentHealth();

var app = builder.Build();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseHttpLogging();
app.UseHttpsRedirection();
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();
app.UseMiddleware<SourceRequestLimitsMiddleware>();
app.MapPost("/api/v1/source/auth", async (HttpContext context) =>
{
    await context.Request.Body.CopyToAsync(Stream.Null, context.RequestAborted);
    return Results.Ok(new { sourceId = context.User.FindFirst(SourceKeyAuthenticationHandler.SourceClaim)!.Value });
}).RequireAuthorization().RequireRateLimiting("sources");
app.MapCarter();
app.MapAgentHealth();
app.MapFallback(() => Results.NotFound()).AllowAnonymous();
app.Run();

public partial class Program;
