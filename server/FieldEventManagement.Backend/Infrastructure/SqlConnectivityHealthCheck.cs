using FieldEventManagement.Backend.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace FieldEventManagement.Backend.Infrastructure;

public sealed partial class SqlConnectivityHealthCheck(IServiceScopeFactory scopes, ILogger<SqlConnectivityHealthCheck> logger) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var database = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            if (!await database.Database.CanConnectAsync(cancellationToken)
                || (await database.Database.GetPendingMigrationsAsync(cancellationToken)).Any())
                return HealthCheckResult.Unhealthy("SQL schema unavailable or migrations pending.");
            return HealthCheckResult.Healthy(database.Database.IsSqlite() ? "SQLite connectivity and migration schema verified." : "SQL connectivity and migration schema verified.");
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
        catch (SqliteException) { return HealthCheckResult.Unhealthy("SQLite database unavailable."); }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "SQL readiness connection failed with error {SqlErrorNumber}")]
    private static partial void LogSqlFailure(ILogger logger, int sqlErrorNumber);
}
