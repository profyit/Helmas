using FieldEventManagement.Backend.Infrastructure;
using FieldEventManagement.Backend.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Options;

namespace FieldEventManagement.Backend.Features.Push;

public sealed partial class PushDeliveryWorker(IServiceScopeFactory scopes, IOptions<OutboxOptions> options,
    TimeProvider clock, ILogger<PushDeliveryWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var store = scope.ServiceProvider.GetRequiredService<PushDeliveryStore>();
                var row = await store.ClaimAsync(stoppingToken);
                if (row is null) { await Task.Delay(options.Value.ScanInterval, clock, stoppingToken); continue; }
                using var activity = TelemetryRegistration.Activities.StartActivity("push.delivery");
                var started = clock.GetTimestamp();
                PushSendResult result;
                try { result = await scope.ServiceProvider.GetRequiredService<PushDelivery>().SendAsync(row, stoppingToken); }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { throw; }
                catch (Exception exception) when (exception is HttpRequestException or OperationCanceledException or System.Net.Sockets.SocketException)
                { result = new(PushOutcome.Retry, "transport-failed"); }
                catch (System.Security.Cryptography.CryptographicException) { result = new(PushOutcome.Rejected, "invalid-protected-subscription"); }
                var outcomeTag = new KeyValuePair<string, object?>("outcome", result.Outcome.ToString());
                TelemetryRegistration.PushDeliveries.Add(1, outcomeTag);
                TelemetryRegistration.PushDeliveryDuration.Record(clock.GetElapsedTime(started).TotalSeconds, outcomeTag);
                activity?.SetTag("push.outcome", result.Outcome.ToString());
                var recorded = await store.CompleteAsync(row, result, stoppingToken);
                LogResult(logger, row.Id, result.Outcome, recorded);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception exception) when (BackendStorage.IsUnavailable(exception))
            { LogStoreFailure(logger, exception.GetType().Name); await Task.Delay(options.Value.ScanInterval, clock, stoppingToken); }
        }
    }
    [LoggerMessage(Level = LogLevel.Information, Message = "Push delivery {DeliveryId}: {Outcome}, recorded {Recorded}")]
    private static partial void LogResult(ILogger logger, Guid deliveryId, PushOutcome outcome, bool recorded);
    [LoggerMessage(Level = LogLevel.Warning, Message = "Push delivery store failure {ErrorCode}; durable work retained")]
    private static partial void LogStoreFailure(ILogger logger, string errorCode);
}
