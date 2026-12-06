using FieldEventManagement.Backend.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Console;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace FieldEventManagement.Backend.Tests;

[Trait("TestType", "Component")]
public sealed class TelemetryRegistrationTests
{
    [Theory]
    [InlineData(null, false)]
    [InlineData("http://127.0.0.1:4317", true)]
    public async Task OtlpIsOptInAndConsoleLoggingRemains(string? endpoint, bool enabled)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(TelemetryRegistration).Assembly.GetName().Name,
            EnvironmentName = "Production"
        });
        // Configure this host only; changing process environment would affect parallel tests.
        builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"] = endpoint;
        builder.AddRequestDiagnostics();
        builder.AddTelemetry();
        await using var app = builder.Build();
        var providers = app.Services.GetServices<ILoggerProvider>();
        Assert.Equal(enabled, providers.Any(provider => provider is OpenTelemetryLoggerProvider));
        Assert.Contains(providers, provider => provider is ConsoleLoggerProvider);
        Assert.NotNull(app.Services.GetRequiredService<TracerProvider>());
        Assert.NotNull(app.Services.GetRequiredService<MeterProvider>());
    }
}
