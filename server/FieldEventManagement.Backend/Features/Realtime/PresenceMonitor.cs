using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Options;

namespace FieldEventManagement.Backend.Features.Realtime;

public sealed class PresenceOptions { public TimeSpan RefreshInterval { get; set; } }
public sealed partial class PresenceMonitor(IServiceScopeFactory scopes, IOptions<PresenceOptions> options, TimeProvider clock,
    ILogger<PresenceMonitor> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var previous = new HashSet<string>(StringComparer.Ordinal);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var presence = scope.ServiceProvider.GetRequiredService<PresencePublisher>();
                var current = await presence.OnlineUsersAsync(stoppingToken);
                if (!previous.SetEquals(current)) { await presence.PublishAsync(stoppingToken); previous = current; }
                await Task.Delay(options.Value.RefreshInterval, clock, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception exception) when (exception is SqlException or DbUpdateException or RetryLimitExceededException)
            { LogFailure(logger, exception.GetType().Name); await Task.Delay(options.Value.RefreshInterval, clock, stoppingToken); }
        }
    }
    [LoggerMessage(Level = LogLevel.Warning, Message = "Presence eligibility check failed {ErrorCode}; retry scheduled")]
    private static partial void LogFailure(ILogger logger, string errorCode);
}
