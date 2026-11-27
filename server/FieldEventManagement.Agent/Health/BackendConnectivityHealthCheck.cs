using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace FieldEventManagement.Agent.Health;

public sealed class BackendConnectivityHealthCheck(HttpClient client) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await client.GetAsync("/health/live", cancellationToken);
            return response.IsSuccessStatusCode ? HealthCheckResult.Healthy("Backend HTTPS connectivity verified.")
                : HealthCheckResult.Unhealthy("Backend returned an unsuccessful status.");
        }
        catch (HttpRequestException)
        {
            return HealthCheckResult.Unhealthy("Backend HTTPS connection failed.");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return HealthCheckResult.Unhealthy("Backend HTTPS probe timed out.");
        }
    }
}
