using System.Diagnostics;
using Carter;
using FieldEventManagement.Backend.Infrastructure;
using Microsoft.AspNetCore.HttpLogging;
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
builder.Services.AddOpenApi();
builder.Services.AddGrpc();
builder.Services.AddOptions<BackendOptions>()
    .BindConfiguration(BackendOptions.SectionName)
    .ValidateOnStart();
builder.Services.AddSingleton<IValidateOptions<BackendOptions>, BackendOptionsValidator>();
builder.Services.AddCors(options => options.AddDefaultPolicy(policy =>
{
    var settings = builder.Configuration.GetSection(BackendOptions.SectionName).Get<BackendOptions>();
    policy.WithOrigins(settings?.AllowedOrigins ?? []).AllowAnyHeader().AllowAnyMethod();
}));
builder.Services.AddHealthChecks().AddCheck<SqlConnectivityHealthCheck>("sql-server", tags: ["ready"]);

var app = builder.Build();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseHttpLogging();
app.UseHttpsRedirection();
app.UseCors();
app.MapCarter();
app.MapHealthChecks("/health/ready");
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}
app.Run();

public partial class Program;
