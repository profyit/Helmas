using System.Net;
using FieldEventManagement.Agent.Health;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace FieldEventManagement.Agent.Tests;

[Trait("TestType", "Component")]
public sealed class ConnectivityHealthTests
{
    [Theory]
    [InlineData("success", HealthStatus.Healthy, "Backend HTTPS connectivity verified.")]
    [InlineData("status", HealthStatus.Unhealthy, "Backend returned an unsuccessful status.")]
    [InlineData("network", HealthStatus.Unhealthy, "Backend HTTPS connection failed.")]
    [InlineData("timeout", HealthStatus.Unhealthy, "Backend HTTPS probe timed out.")]
    public async Task ProbeSeparatesTransportFailureTimeoutAndHttpFailure(string outcome, HealthStatus expected, string description)
    {
        using var handler = new ProbeResponse(outcome);
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://backend.tests.localhost") };
        var result = await new BackendConnectivityHealthCheck(http).CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);
        Assert.Equal(expected, result.Status);
        Assert.Equal(description, result.Description);
        Assert.Equal(1, handler.Calls);
    }

    [Fact]
    public async Task CallerCancellationPropagatesRatherThanBecomingAProbeTimeout()
    {
        using var handler = new ProbeResponse("timeout");
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://backend.tests.localhost") };
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new BackendConnectivityHealthCheck(http)
            .CheckHealthAsync(new HealthCheckContext(), cancellation.Token));
    }

    private sealed class ProbeResponse(string outcome) : HttpMessageHandler
    {
        public int Calls { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            Assert.Equal("/health/live", request.RequestUri!.AbsolutePath);
            if (outcome == "network") return Task.FromException<HttpResponseMessage>(new HttpRequestException("Controlled connection failure."));
            if (outcome == "timeout") return Task.FromException<HttpResponseMessage>(new OperationCanceledException());
            return Task.FromResult(new HttpResponseMessage(outcome == "success" ? HttpStatusCode.OK : HttpStatusCode.ServiceUnavailable));
        }
    }
}
