using System.Data.Common;
using FieldEventManagement.Backend.Infrastructure;
using FieldEventManagement.Backend.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging.Abstractions;

namespace FieldEventManagement.Backend.Tests.Integration;

[Trait("Category", "Integration")]
[Trait("TestType", "Integration")]
public sealed class SqlHealthCoverageTests(SqlDatabaseFixture fixture) : IClassFixture<SqlDatabaseFixture>
{
    [Theory]
    [InlineData("healthy", HealthStatus.Healthy, "SQL connectivity and migration schema verified.")]
    [InlineData("unavailable", HealthStatus.Unhealthy, "SQL schema unavailable or migrations pending.")]
    [InlineData("configuration", HealthStatus.Unhealthy, "SQL connection could not be initialized.")]
    [InlineData("migration-read", HealthStatus.Unhealthy, "SQL Server unavailable.")]
    public async Task HealthProbeReportsDistinctConnectionSchemaAndInitializationBoundaries(string fault, HealthStatus expected, string description)
    {
        var invalid = new SqlConnectionStringBuilder(fixture.ConnectionString) { InitialCatalog = $"MissingHealthTest_{Guid.NewGuid():N}" }.ConnectionString;
        var failure = new FailMigrationRead(invalid);
        var services = new ServiceCollection();
        if (fault != "configuration") services.AddDbContext<AppDbContext>(options =>
        {
            options.UseSqlServer(fault == "unavailable" ? invalid : fixture.ConnectionString).UseOpenIddict();
            if (fault == "migration-read") options.AddInterceptors(failure);
        });
        await using var provider = services.BuildServiceProvider();
        var check = new SqlConnectivityHealthCheck(provider.GetRequiredService<IServiceScopeFactory>(), NullLogger<SqlConnectivityHealthCheck>.Instance);
        var result = await check.CheckHealthAsync(new HealthCheckContext(), CancellationToken.None);
        Assert.Equal(expected, result.Status);
        Assert.Equal(description, result.Description);
        Assert.Null(result.Exception);
        if (fault == "migration-read") Assert.Equal(1, failure.Calls);
    }

    private sealed class FailMigrationRead(string unavailableConnection) : DbCommandInterceptor
    {
        public int Calls;
        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData,
            InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            if (command.CommandText.Contains("__EFMigrationsHistory", StringComparison.Ordinal))
            {
                Calls++;
                await using var connection = new SqlConnection(unavailableConnection);
                await connection.OpenAsync(cancellationToken);
                throw new InvalidOperationException("The isolated missing database must reject the connection.");
            }
            return result;
        }
    }
}
