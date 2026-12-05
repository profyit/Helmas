using FieldEventManagement.Backend.Infrastructure;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace FieldEventManagement.Backend.Persistence;

public sealed class BackendDatabaseInitializer(IServiceScopeFactory scopes, IConfiguration configuration, IOptions<BackendOptions> options) : IHostedService
{

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(options.Value.InitializationTimeout);
        await using var scope = scopes.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        if (context.Database.IsSqlite()) BackendStorage.PrepareSqlite(context.Database.GetConnectionString()!);
        else RequireApplicationCatalog(context.Database.GetConnectionString()!);
        if (configuration.GetValue<bool>("Database:ApplyMigrationsOnStartup"))
            await context.Database.MigrateAsync(deadline.Token);
        if (!await context.Database.CanConnectAsync(deadline.Token) || (await context.Database.GetPendingMigrationsAsync(deadline.Token)).Any())
            throw new InvalidOperationException("Backend database schema is unavailable or has pending migrations. Apply the reviewed EF migrations.");
        await context.Events.AnyAsync(deadline.Token);
        if (context.Database.IsSqlite()) await context.Database.ExecuteSqlRawAsync("PRAGMA journal_mode=WAL;", deadline.Token);
        await scope.ServiceProvider.GetRequiredService<DemoDataSeeder>().SeedAsync(deadline.Token);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private static void RequireApplicationCatalog(string connection)
    {
        var catalog = new SqlConnectionStringBuilder(connection).InitialCatalog;
        if (string.IsNullOrWhiteSpace(catalog) || new[] { "master", "model", "msdb", "tempdb" }.Contains(catalog, StringComparer.OrdinalIgnoreCase))
            throw new InvalidOperationException("Backend:SqlConnectionString must target a dedicated application database.");
    }
}
