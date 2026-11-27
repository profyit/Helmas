using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace FieldEventManagement.Backend.Infrastructure;

public sealed partial class SqlConnectivityHealthCheck(IOptions<BackendOptions> options, ILogger<SqlConnectivityHealthCheck> logger) : IHealthCheck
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
        catch (SqlException exception)
        {
            LogSqlFailure(logger, exception.Number);
            return HealthCheckResult.Unhealthy("SQL Server unavailable.");
        }
        catch (InvalidOperationException)
        {
            return HealthCheckResult.Unhealthy("SQL connection could not be initialized.");
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "SQL readiness connection failed with error {SqlErrorNumber}")]
    private static partial void LogSqlFailure(ILogger logger, int sqlErrorNumber);
}
