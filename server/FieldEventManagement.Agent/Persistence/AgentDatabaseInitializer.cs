using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace FieldEventManagement.Agent.Persistence;

public sealed class AgentDatabaseInitializer(IServiceScopeFactory scopes, IConfiguration configuration) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AgentDbContext>();
        if (context.Database.IsSqlite()) PrepareStorage(new SqliteConnectionStringBuilder(context.Database.GetConnectionString()));
        else RequireApplicationCatalog(context.Database.GetConnectionString()!);
        if (configuration.GetValue<bool>("Database:ApplyMigrationsOnStartup"))
            await context.Database.MigrateAsync(cancellationToken);
        if (!await context.Database.CanConnectAsync(cancellationToken) || (await context.Database.GetPendingMigrationsAsync(cancellationToken)).Any())
            throw new InvalidOperationException("Agent database schema is unavailable or has pending migrations. Apply the reviewed EF migrations.");
        await context.QueuedEvents.AnyAsync(cancellationToken);
        await context.IngestionReceipts.AnyAsync(cancellationToken);
        if (context.Database.IsSqlite()) await context.Database.ExecuteSqlRawAsync("PRAGMA journal_mode=WAL;", cancellationToken);
    }

    private static void PrepareStorage(SqliteConnectionStringBuilder settings)
    {
        if (string.IsNullOrWhiteSpace(settings.DataSource) || settings.DataSource == ":memory:" || settings.Mode == SqliteOpenMode.Memory)
            throw new InvalidOperationException("ConnectionStrings:AgentDatabase must target a durable SQLite file.");
        var directory = Path.GetDirectoryName(Path.GetFullPath(settings.DataSource));
        if (directory is not null) Directory.CreateDirectory(directory);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private static void RequireApplicationCatalog(string connection)
    {
        var catalog = new SqlConnectionStringBuilder(connection).InitialCatalog;
        if (string.IsNullOrWhiteSpace(catalog) || new[] { "master", "model", "msdb", "tempdb" }.Contains(catalog, StringComparer.OrdinalIgnoreCase))
            throw new InvalidOperationException("ConnectionStrings:AgentDatabase must target a dedicated application database.");
    }
}
