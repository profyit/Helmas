using FieldEventManagement.Backend.Infrastructure;
using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Options;

namespace FieldEventManagement.Backend.Persistence;

public static class BackendStorage
{
    public static void AddBackendStorage(this IServiceCollection services)
    {
        services.AddDbContext<SqliteAppDbContext>((provider, options) => options.UseSqlite(
            provider.GetRequiredService<IOptions<BackendOptions>>().Value.SqliteConnectionString).UseOpenIddict());
        services.AddDbContext<AppDbContext>((provider, options) => options.UseSqlServer(
            provider.GetRequiredService<IOptions<BackendOptions>>().Value.SqlConnectionString,
            sql => sql.EnableRetryOnFailure(provider.GetRequiredService<IOptions<BackendOptions>>().Value.SqlRetryCount)).UseOpenIddict());
        services.AddScoped<AppDbContext>(provider => provider.GetRequiredService<IOptions<BackendOptions>>().Value.DatabaseProvider == BackendDatabaseProvider.Sqlite
            ? provider.GetRequiredService<SqliteAppDbContext>()
            : new AppDbContext(provider.GetRequiredService<DbContextOptions<AppDbContext>>()));
    }

    public static bool IsUniqueViolation(DbUpdateException exception) => exception.InnerException is
        SqlException { Number: 2601 or 2627 } or SqliteException { SqliteExtendedErrorCode: 1555 or 2067 };

    public static bool IsUnavailable(Exception exception) => exception is SqlException or SqliteException or DbUpdateException or RetryLimitExceededException;

    public static void PrepareSqlite(string connection)
    {
        var settings = new SqliteConnectionStringBuilder(connection);
        if (string.IsNullOrWhiteSpace(settings.DataSource) || settings.DataSource == ":memory:" || settings.Mode == SqliteOpenMode.Memory)
            throw new InvalidOperationException("Backend SQLite storage must be a durable file.");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(settings.DataSource))!);
    }
}
