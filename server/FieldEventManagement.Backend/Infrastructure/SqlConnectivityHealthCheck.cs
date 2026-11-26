using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace FieldEventManagement.Backend.Infrastructure;

public sealed class SqlConnectivityHealthCheck(IOptions<BackendOptions> options) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await using var connection = new SqlConnection(options.Value.SqlConnectionString);
            await connection.OpenAsync(cancellationToken);
            return HealthCheckResult.Healthy("SQL connectivity verified; domain schema verification is not implemented yet.");
        }
        catch (Exception exception) when (exception is SqlException or InvalidOperationException)
        {
            return HealthCheckResult.Unhealthy("SQL Server unavailable.");
        }
    }
}
