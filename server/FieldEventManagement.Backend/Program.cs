using Carter;
using FieldEventManagement.Backend.Infrastructure;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<UnexpectedExceptionHandler>();
builder.Services.AddCarter();
builder.Services.AddOpenApi();
builder.Services.AddGrpc();
builder.Services.AddOptions<BackendOptions>()
    .BindConfiguration(BackendOptions.SectionName)
    .Validate(BackendOptions.IsValid, "Backend requires an encrypted SQL connection and explicit HTTPS client origins.")
    .ValidateOnStart();
builder.Services.AddCors(options => options.AddDefaultPolicy(policy =>
{
    var settings = builder.Configuration.GetSection(BackendOptions.SectionName).Get<BackendOptions>();
    policy.WithOrigins(settings?.AllowedOrigins ?? []).AllowAnyHeader().AllowAnyMethod();
}));
builder.Services.AddHealthChecks().AddCheck<SqlConnectivityHealthCheck>("sql-server", tags: ["ready"]);

var app = builder.Build();
app.UseExceptionHandler();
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
