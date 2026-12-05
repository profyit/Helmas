using System.Diagnostics;
using System.Diagnostics.Metrics;
using Microsoft.AspNetCore.Http;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace FieldEventManagement.Agent.Infrastructure;

/// <summary>Owns the Agent's OpenTelemetry registration, activity source and domain meters.</summary>
public static class TelemetryRegistration
{
    public const string ActivitySourceName = "FieldEventManagement.Agent";
    public const string MeterName = "FieldEventManagement.Agent";

    public static readonly ActivitySource Activities = new(ActivitySourceName);
    public static readonly Meter Meter = new(MeterName);

    public static readonly Counter<long> QueueForwardings = Meter.CreateCounter<long>("queue.forwardings",
        description: "Durable queue forwarding attempts by transport and disposition.");
    public static readonly Counter<long> QueueDeadLetters = Meter.CreateCounter<long>("queue.dead_letters",
        description: "Durable queue rows moved to the dead-letter state.");

    /// <summary>OTLP export is opt-in through the standard OTEL_EXPORTER_OTLP_ENDPOINT configuration value.</summary>
    public static bool OtlpExportEnabled(IConfiguration configuration) =>
        !string.IsNullOrWhiteSpace(configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]);

    public static void AddTelemetry(this WebApplicationBuilder builder)
    {
        var exportOtlp = OtlpExportEnabled(builder.Configuration);
        var telemetry = builder.AddOpenTelemetry();
        if (exportOtlp) telemetry.UseOtlpExporter();
        telemetry.WithTracing(tracing =>
        {
            tracing.AddAspNetCoreInstrumentation(options => options.Filter = TracedRequest);
            tracing.AddHttpClientInstrumentation();
            tracing.AddSource(ActivitySourceName);
            if (builder.Environment.IsDevelopment()) tracing.AddConsoleExporter();
        });
        telemetry.WithMetrics(metrics =>
        {
            metrics.AddAspNetCoreInstrumentation();
            metrics.AddHttpClientInstrumentation();
            metrics.AddMeter("System.Runtime");
            metrics.AddMeter(MeterName);
            metrics.AddInstrumentation<QueueBacklogGauge>();
            if (builder.Environment.IsDevelopment()) metrics.AddConsoleExporter();
        });
        if (exportOtlp)
            telemetry.WithLogging(configureBuilder: null, configureOptions: options => options.IncludeScopes = true);
    }

    /// <summary>Health probes poll frequently; keep their metrics but drop their spans.</summary>
    public static bool TracedRequest(HttpContext context) => !context.Request.Path.StartsWithSegments("/health");
}
