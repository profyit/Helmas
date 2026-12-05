using System.Text.Json;
using FieldEventManagement.Agent.Configuration;
using FieldEventManagement.Agent.Infrastructure;
using FieldEventManagement.Agent.Ingestion;
using FieldEventManagement.Agent.Persistence;
using FieldEventManagement.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OpenIddict.Abstractions;

namespace FieldEventManagement.Agent.Delivery;

public sealed partial class QueueForwardingWorker(IServiceScopeFactory scopes, QueueWakeup wakeup,
    IOptions<DeliveryOptions> options, TimeProvider clock, ILogger<QueueForwardingWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var tasks = Enumerable.Range(0, options.Value.MaxConcurrency).Select(_ => RunLaneAsync(stoppingToken));
        await Task.WhenAll(tasks);
    }

    /// <summary>Delivers one leased item at a time; interrupted work remains recoverable after lease expiry.</summary>
    private async Task RunLaneAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var store = scope.ServiceProvider.GetRequiredService<QueueDeliveryStore>();
                var owner = Guid.NewGuid().ToString("N");
                var rows = await store.ClaimAsync(owner, 1, cancellationToken);
                if (rows.Count == 0) { await wakeup.WaitAsync(options.Value.ScanInterval, cancellationToken); continue; }
                var row = rows[0];
                using var activity = TelemetryRegistration.Activities.StartActivity("queue.forward");
                activity?.SetTag("queue.transport", options.Value.Transport.ToString());
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                timeout.CancelAfter(options.Value.Timeout);
                var result = await DeliverAsync(scope.ServiceProvider.GetRequiredService<IEventTransport>(), row, timeout.Token, cancellationToken);
                // A new operation/context owns completion; the claim scope never crosses threads.
                await using var completion = scopes.CreateAsyncScope();
                var recorded = await completion.ServiceProvider.GetRequiredService<QueueDeliveryStore>()
                    .CompleteAsync(row.MessageId, owner, result, cancellationToken);
                TelemetryRegistration.QueueForwardings.Add(1,
                    new("transport", options.Value.Transport.ToString()), new("disposition", result.Disposition.ToString()));
                activity?.SetTag("queue.disposition", result.Disposition.ToString());
                activity?.SetTag("queue.recorded", recorded);
                LogDelivery(logger, row.MessageId, options.Value.Transport, row.Attempts, result.Disposition, result.ErrorCode, recorded);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { break; }
            catch (Exception exception) when (AgentStorage.IsUnavailable(exception))
            {
                LogStoreFailure(logger, exception.GetType().Name);
                await Task.Delay(options.Value.ScanInterval, clock, cancellationToken);
            }
        }
    }

    /// <summary>Classifies delivery failures for durable retry; host shutdown cancellation propagates without completion.</summary>
    private static async Task<DeliveryResult> DeliverAsync(IEventTransport transport, QueuedEvent row,
        CancellationToken timeoutToken, CancellationToken stoppingToken)
    {
        try
        {
            var payload = JsonSerializer.Deserialize<EventPayload>(row.PayloadJson, CanonicalPayload.JsonOptions)
                ?? throw new JsonException("Stored payload is missing.");
            return await transport.DeliverAsync(new(row.MessageId, payload, CanonicalPayload.Hash(row.PayloadJson)), timeoutToken);
        }
        catch (OperationCanceledException) when (!stoppingToken.IsCancellationRequested)
        { return new(DeliveryDisposition.Retry, "timeout"); }
        catch (HttpRequestException) { return new(DeliveryDisposition.Retry, "network-unavailable"); }
        catch (OpenIddictExceptions.ProtocolException exception)
        {
            return new(exception.Error is OpenIddictConstants.Errors.ServerError or OpenIddictConstants.Errors.TemporarilyUnavailable
                ? DeliveryDisposition.Retry : DeliveryDisposition.DeadLetter, "machine-authentication");
        }
        catch (JsonException) { return new(DeliveryDisposition.DeadLetter, "invalid-stored-payload"); }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Delivery {MessageId} via {Transport} attempt {Attempt}: {Outcome}, code {ErrorCode}, recorded {Recorded}")]
    private static partial void LogDelivery(ILogger logger, Guid messageId, DeliveryTransport transport, int attempt,
        DeliveryDisposition outcome, string? errorCode, bool recorded);
    [LoggerMessage(Level = LogLevel.Warning, Message = "Queue storage operation failed ({ExceptionType}); durable work retained")]
    private static partial void LogStoreFailure(ILogger logger, string exceptionType);
}
