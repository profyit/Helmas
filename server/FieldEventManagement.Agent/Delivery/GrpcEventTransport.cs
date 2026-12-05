using FieldEventManagement.Agent.Authentication;
using FieldEventManagement.Agent.Configuration;
using FieldEventManagement.Contracts;
using FieldEventManagement.Contracts.Grpc;
using Grpc.Core;
using Microsoft.Extensions.Options;

namespace FieldEventManagement.Agent.Delivery;

public sealed class GrpcEventTransport(FieldEventManagement.Contracts.Grpc.Ingestion.IngestionClient client, MachineTokenCache tokens,
    IOptions<DeliveryOptions> options, TimeProvider clock) : IEventTransport
{
    private static readonly StatusCode[] RetryableStatusCodes = [StatusCode.Unavailable, StatusCode.DeadlineExceeded,
        StatusCode.ResourceExhausted, StatusCode.Aborted, StatusCode.Internal, StatusCode.Unknown];
    public async Task<DeliveryResult> DeliverAsync(DeliveryEnvelope envelope, CancellationToken cancellationToken)
    {
        for (var authenticationAttempt = 0; authenticationAttempt < MachineTokenCache.MaximumAuthenticationAttempts; authenticationAttempt++)
        {
            try
            {
                var receipt = await client.SubmitEventAsync(ProtobufEventMapping.ToProtobuf(envelope),
                    deadline: clock.GetUtcNow().UtcDateTime + options.Value.Timeout, cancellationToken: cancellationToken);
                return ProtobufEventMapping.IsValidReceipt(receipt, envelope.MessageId) ? DeliveryResult.Success
                    : new(DeliveryDisposition.Retry, "invalid-receipt");
            }
            catch (RpcException exception) when (exception.StatusCode == StatusCode.Unauthenticated && authenticationAttempt == 0)
            {
                await tokens.InvalidateAsync(cancellationToken);
            }
            catch (RpcException) when (cancellationToken.IsCancellationRequested)
            { cancellationToken.ThrowIfCancellationRequested(); throw; }
            catch (RpcException exception)
            {
                return ClassifyFailure(exception);
            }
        }
        throw new InvalidOperationException("Authentication retry budget exhausted.");
    }

    private static DeliveryResult ClassifyFailure(RpcException exception)
    {
        var disposition = RetryableStatusCodes.Contains(exception.StatusCode)
            ? DeliveryDisposition.Retry : DeliveryDisposition.DeadLetter;
        return new(disposition, "grpc-" + exception.StatusCode, RetryDelay(exception.Trailers));
    }

    private static TimeSpan? RetryDelay(Metadata trailers) =>
        int.TryParse(trailers.GetValue("retry-after"), out var seconds) && seconds > 0 ? TimeSpan.FromSeconds(seconds) : null;
}
