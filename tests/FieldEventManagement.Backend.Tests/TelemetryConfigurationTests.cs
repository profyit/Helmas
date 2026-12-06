using FieldEventManagement.Backend.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;

namespace FieldEventManagement.Backend.Tests;

[Trait("TestType", "Unit")]
public sealed class TelemetryConfigurationTests
{
    [Theory]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    [InlineData("http://127.0.0.1:4317", true)]
    [InlineData("https://collector.example.test:4318", true)]
    public void OtlpExportFollowsTheStandardEndpointVariable(string? value, bool expected)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["OTEL_EXPORTER_OTLP_ENDPOINT"] = value })
            .Build();
        Assert.Equal(expected, TelemetryRegistration.OtlpExportEnabled(configuration));
    }

    [Fact]
    public void OtlpExportIsOffWhenTheVariableIsAbsent()
    {
        Assert.False(TelemetryRegistration.OtlpExportEnabled(new ConfigurationBuilder().Build()));
    }

    [Theory]
    [InlineData("/health", false)]
    [InlineData("/health/live", false)]
    [InlineData("/health/ready", false)]
    [InlineData("/health/diagnostics", false)]
    [InlineData("/api/v1/events", true)]
    [InlineData("/api/v1/ingestion/events", true)]
    [InlineData("/", true)]
    public void HealthProbesAreExcludedFromSpansButNotFromOtherRequests(string path, bool expected)
    {
        var context = new DefaultHttpContext();
        context.Request.Path = path;
        Assert.Equal(expected, TelemetryRegistration.TracedRequest(context));
    }
}
