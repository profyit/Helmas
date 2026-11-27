using System.Diagnostics;
using Carter;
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
builder.Services.AddOpenApi();
builder.Services.AddGrpc();
builder.Services.AddOptions<BackendOptions>()
    .BindConfiguration(BackendOptions.SectionName)
    .ValidateOnStart();
builder.Services.AddSingleton<IValidateOptions<BackendOptions>, BackendOptionsValidator>();
builder.Services.AddDbContext<AppDbContext>((services, options) => options.UseSqlServer(
    services.GetRequiredService<IOptions<BackendOptions>>().Value.SqlConnectionString,
    sql => sql.EnableRetryOnFailure(3)).UseOpenIddict());
builder.Services.AddIdentityCore<AppUser>().AddRoles<IdentityRole>().AddEntityFrameworkStores<AppDbContext>();
builder.Services.AddOpenIddict().AddCore(options => options.UseEntityFrameworkCore().UseDbContext<AppDbContext>());
builder.Services.Configure<DemoOptions>(builder.Configuration.GetSection("Demo"));
builder.Services.AddScoped<DemoDataSeeder>();
builder.Services.AddHostedService<BackendDatabaseInitializer>();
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
