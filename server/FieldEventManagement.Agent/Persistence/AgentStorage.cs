using System.Data.Common;
using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Options;

namespace FieldEventManagement.Agent.Persistence;

public enum AgentDatabaseProvider { SqlServer = 1, Sqlite = 2 }

public sealed class AgentDatabaseOptions
{
    public const string SectionName = "AgentDatabase";
    public AgentDatabaseProvider Provider { get; set; } = AgentDatabaseProvider.SqlServer;
}

public static class AgentStorage
{
    private const int QueueWriteLockTimeoutMilliseconds = 5000;
    private const int QueueWriteLockErrorNumber = 50001;

    public static void AddAgentStorage(this IServiceCollection services)
    {
        services.AddOptions<AgentDatabaseOptions>().BindConfiguration(AgentDatabaseOptions.SectionName)
            .Validate(value => Enum.IsDefined(value.Provider), "AgentDatabase:Provider is invalid.").ValidateOnStart();
        services.AddDbContext<AgentDbContext>((provider, options) => options.UseSqlite(Connection(provider)));
        services.AddDbContext<SqlServerAgentDbContext>((provider, options) => ConfigureSqlServer(options, Connection(provider)));
        services.AddScoped<AgentDbContext>(provider => provider.GetRequiredService<IOptions<AgentDatabaseOptions>>().Value.Provider == AgentDatabaseProvider.Sqlite
            ? new AgentDbContext(provider.GetRequiredService<DbContextOptions<AgentDbContext>>())
            : provider.GetRequiredService<SqlServerAgentDbContext>());
    }

    private static string Connection(IServiceProvider provider) => provider.GetRequiredService<IConfiguration>().GetConnectionString("AgentDatabase")
        ?? throw new InvalidOperationException("ConnectionStrings:AgentDatabase is required.");

    public static void ConfigureSqlServer(DbContextOptionsBuilder options, string connection)
    {
        var settings = new SqlConnectionStringBuilder(connection);
        if (string.IsNullOrWhiteSpace(settings.DataSource) || string.IsNullOrWhiteSpace(settings.InitialCatalog)
            || settings.Encrypt == SqlConnectionEncryptOption.Optional || settings.TrustServerCertificate)
            throw new InvalidOperationException("Agent SQL storage requires a server, dedicated database, encryption and certificate validation.");
        // Queue operations own their short explicit transaction; source retries and the worker poll
        // reconcile receipts/leases after failure. Do not enable an incompatible implicit EF retry.
        options.UseSqlServer(connection).AddInterceptors(new StorageConnectionInterceptor());
    }

    public static bool IsUnavailable(Exception exception) => exception switch
    {
        IOException => true,
        // EF's non-retrying SQL execution strategy wraps transient provider errors.
        InvalidOperationException { InnerException: { } inner } => IsUnavailable(inner),
        _ => IsDatabaseFailure(exception)
    };

    private static bool IsDatabaseFailure(Exception exception) =>
        exception is SqlException or SqliteException or DbUpdateException or RetryLimitExceededException;

    // SqlClient pool timeouts are untyped InvalidOperationExceptions. Classify them at
    // the connection boundary, preserving provider exceptions for EF's database existence probes.
    private sealed class StorageConnectionInterceptor : DbConnectionInterceptor
    {
        public override void ConnectionFailed(DbConnection connection, ConnectionErrorEventData eventData)
        {
            if (eventData.Exception is InvalidOperationException)
                throw new IOException("Durable storage connection failed.", eventData.Exception);
        }

        public override Task ConnectionFailedAsync(DbConnection connection, ConnectionErrorEventData eventData,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ConnectionFailed(connection, eventData);
            return Task.CompletedTask;
        }
    }

    public static async Task<IDbContextTransaction> BeginWriteAsync(AgentDbContext database, CancellationToken cancellationToken)
    {
        var transaction = await database.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken);
        try
        {
            if (database.Database.IsSqlServer())
                await database.Database.ExecuteSqlInterpolatedAsync($"""
                    DECLARE @result int;
                    EXEC @result = sys.sp_getapplock @Resource=N'Helmas.Agent.Queue',
                        @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout={QueueWriteLockTimeoutMilliseconds};
                    IF @result < 0 THROW {QueueWriteLockErrorNumber}, 'Agent queue write lock unavailable.', 1;
                    """, cancellationToken);
            return transaction;
        }
        catch { await transaction.DisposeAsync(); throw; }
    }
}
