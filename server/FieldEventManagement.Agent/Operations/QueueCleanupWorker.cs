using FieldEventManagement.Agent.Configuration;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace FieldEventManagement.Agent.Operations;

public sealed partial class QueueCleanupWorker(IServiceScopeFactory scopes, IOptions<DeliveryOptions> options,
    TimeProvider clock, ILogger<QueueCleanupWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(options.Value.CleanupInterval, clock);
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<QueueMaintenance>().CleanupAsync(stoppingToken);
            }
            catch (Exception exception) when (exception is SqliteException or DbUpdateException or IOException)
            { LogCleanupFailure(logger, exception.GetType().Name); }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Delivered payload cleanup failed ({ExceptionType}); data retained")]
    private static partial void LogCleanupFailure(ILogger logger, string exceptionType);
}
