using FieldEventManagement.Backend.Infrastructure;
using FieldEventManagement.Backend.Persistence;
using FieldEventManagement.Backend.Persistence.Entities;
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
                await DispatchAsync(row, store, scope.ServiceProvider.GetRequiredService<OutboxDispatcher>(), stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception exception) when (BackendStorage.IsUnavailable(exception))
            {
                LogStoreFailure(logger, exception.GetType().Name);
                await Task.Delay(options.Value.ScanInterval, clock, stoppingToken);
            }
        }
    }

    private async Task DispatchAsync(OutboxMessage row, OutboxStore store, OutboxDispatcher dispatcher,
        CancellationToken stoppingToken)
    {
        using var activity = TelemetryRegistration.Activities.StartActivity("outbox.dispatch");
        activity?.SetTag("outbox.work_kind", row.WorkKind.ToString());
        var error = await TrySendAsync(row, dispatcher, stoppingToken);
        var recorded = await RecordAttemptAsync(row, store, error, stoppingToken);
        activity?.SetTag("outbox.outcome", error ?? "success");
        activity?.SetTag("outbox.recorded", recorded);
        LogDelivery(logger, row.Id, row.OperationId, row.Attempts, error, recorded);
    }

    private async Task<string?> TrySendAsync(OutboxMessage row, OutboxDispatcher dispatcher, CancellationToken stoppingToken)
    {
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
            timeout.CancelAfter(options.Value.SendTimeout);
            await dispatcher.SendAsync(row, timeout.Token);
            return null;
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { throw; }
        catch (Exception exception) { return exception.GetType().Name; }
    }

    private static async Task<bool> RecordAttemptAsync(OutboxMessage row, OutboxStore store, string? error,
        CancellationToken stoppingToken)
    {
        if (row.WorkKind == OutboxWorkKind.NotificationDelivery && row.AcknowledgementEligibleAtUtc is null
            && await store.HasAcknowledgementEligibilityAsync(row.Id, stoppingToken))
        {
            await store.RecordSignalAttemptAsync(row, error, stoppingToken);
            return false;
        }
        return await store.CompleteAsync(row, error, stoppingToken);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Outbox {OutboxId} operation {OperationId} attempt {Attempt}: error {ErrorCode}, recorded {Recorded}")]
    private static partial void LogDelivery(ILogger logger, Guid outboxId, Guid operationId, int attempt, string? errorCode, bool recorded);
    [LoggerMessage(Level = LogLevel.Warning, Message = "Outbox storage failure ({ErrorCode}); durable work retained")]
    private static partial void LogStoreFailure(ILogger logger, string errorCode);
}
