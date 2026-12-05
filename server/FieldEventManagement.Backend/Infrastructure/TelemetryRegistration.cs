using System.Diagnostics;
using System.Diagnostics.Metrics;
using Microsoft.AspNetCore.Http;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace FieldEventManagement.Backend.Infrastructure;

/// <summary>Owns the Backend's OpenTelemetry registration, activity source and domain meters.</summary>
public static class TelemetryRegistration
{
    public const string ActivitySourceName = "FieldEventManagement.Backend";
    public const string MeterName = "FieldEventManagement.Backend";

    public static readonly ActivitySource Activities = new(ActivitySourceName);
    public static readonly Meter Meter = new(MeterName);

    public static readonly Counter<long> WorkflowCommands = Meter.CreateCounter<long>("workflow.commands",
        description: "Workflow command outcomes by command kind and disposition.");
    public static readonly Counter<long> PushDeliveries = Meter.CreateCounter<long>("push.deliveries",
        description: "Push delivery attempts by provider outcome.");
    public static readonly Histogram<double> PushDeliveryDuration = Meter.CreateHistogram<double>("push.delivery.duration",
        unit: "s", description: "Push delivery send duration by provider outcome.");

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
            metrics.AddInstrumentation<OutboxBacklogGauge>();
            if (builder.Environment.IsDevelopment()) metrics.AddConsoleExporter();
        });
        if (exportOtlp)
            telemetry.WithLogging(configureBuilder: null, configureOptions: options => options.IncludeScopes = true);
    }

    /// <summary>Health probes poll frequently; keep their metrics but drop their spans.</summary>
    public static bool TracedRequest(HttpContext context) => !context.Request.Path.StartsWithSegments("/health");
}
