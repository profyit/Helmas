using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace FieldEventManagement.Backend.Persistence;

public sealed class BackendDatabaseInitializer(IServiceScopeFactory scopes, IConfiguration configuration) : IHostedService
{
    private static readonly TimeSpan InitializationTimeout = TimeSpan.FromMinutes(1);

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(InitializationTimeout);
        await using var scope = scopes.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var catalog = new SqlConnectionStringBuilder(context.Database.GetConnectionString()).InitialCatalog;
        if (string.IsNullOrWhiteSpace(catalog) || new[] { "master", "model", "msdb", "tempdb" }.Contains(catalog, StringComparer.OrdinalIgnoreCase))
            throw new InvalidOperationException("Backend:SqlConnectionString must target a dedicated application database.");
        if (configuration.GetValue<bool>("Database:ApplyMigrationsOnStartup"))
            await context.Database.MigrateAsync(deadline.Token);
        if (!await context.Database.CanConnectAsync(deadline.Token) || (await context.Database.GetPendingMigrationsAsync(deadline.Token)).Any())
            throw new InvalidOperationException("Backend database schema is unavailable or has pending migrations. Apply the reviewed EF migrations.");
        await context.Events.Select(value => value.Id).Take(1).ToListAsync(deadline.Token);
        await scope.ServiceProvider.GetRequiredService<DemoDataSeeder>().SeedAsync(deadline.Token);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
