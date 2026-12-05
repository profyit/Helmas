using FieldEventManagement.Backend.Infrastructure;
using FieldEventManagement.Backend.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Options;

namespace FieldEventManagement.Backend.Features.Outbox;

public sealed partial class OutboxWorker(IServiceScopeFactory scopes, IOptions<OutboxOptions> options,
    TimeProvider clock, ILogger<OutboxWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var store = scope.ServiceProvider.GetRequiredService<OutboxStore>();
                var row = await store.ClaimAsync(stoppingToken);
                if (row is null) { await Task.Delay(options.Value.ScanInterval, clock, stoppingToken); continue; }
                using var activity = TelemetryRegistration.Activities.StartActivity("outbox.dispatch");
                activity?.SetTag("outbox.work_kind", row.WorkKind.ToString());
                string? error = null;
                try
                {
                    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
                    timeout.CancelAfter(options.Value.SendTimeout);
                    await scope.ServiceProvider.GetRequiredService<OutboxDispatcher>().SendAsync(row, timeout.Token);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { throw; }
                catch (Exception exception) { error = exception.GetType().Name; }
                var recorded = false;
                if (row.WorkKind == Persistence.Entities.OutboxWorkKind.NotificationDelivery && row.AcknowledgementEligibleAtUtc is null
                    && await store.HasAcknowledgementEligibilityAsync(row.Id, stoppingToken))
                    await store.RecordSignalAttemptAsync(row, error, stoppingToken);
                else recorded = await store.CompleteAsync(row, error, stoppingToken);
                activity?.SetTag("outbox.outcome", error ?? "success");
                activity?.SetTag("outbox.recorded", recorded);
                LogDelivery(logger, row.Id, row.OperationId, row.Attempts, error, recorded);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception exception) when (BackendStorage.IsUnavailable(exception))
            {
                LogStoreFailure(logger, exception.GetType().Name);
                await Task.Delay(options.Value.ScanInterval, clock, stoppingToken);
            }
        }
    }
    [LoggerMessage(Level = LogLevel.Information, Message = "Outbox {OutboxId} operation {OperationId} attempt {Attempt}: error {ErrorCode}, recorded {Recorded}")]
    private static partial void LogDelivery(ILogger logger, Guid outboxId, Guid operationId, int attempt, string? errorCode, bool recorded);
    [LoggerMessage(Level = LogLevel.Warning, Message = "Outbox storage failure ({ErrorCode}); durable work retained")]
    private static partial void LogStoreFailure(ILogger logger, string errorCode);
}
