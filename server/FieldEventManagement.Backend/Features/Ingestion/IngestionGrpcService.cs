using FieldEventManagement.Backend.Authentication;
using FieldEventManagement.Backend.Persistence;
using FieldEventManagement.Contracts;
using FieldEventManagement.Contracts.Grpc;
using Grpc.Core;
using Microsoft.AspNetCore.Authorization;
using OpenIddict.Abstractions;

namespace FieldEventManagement.Backend.Features.Ingestion;

[Authorize(Policy = AuthPolicies.Machine)]
public sealed partial class IngestionGrpcService(EventIngestionService handler, ILogger<IngestionGrpcService> logger)
    : Contracts.Grpc.Ingestion.IngestionBase
{
    public override async Task<EventReceipt> SubmitEvent(EventEnvelope request, ServerCallContext context)
    {
        if (!Guid.TryParse(request.MessageId, out var id)) throw new RpcException(new(StatusCode.InvalidArgument, "Invalid MessageId."));
        var payload = ProtobufEventMapping.ToPayload(request);
        var validation = await new EventPayloadValidator().ValidateAsync(payload, context.CancellationToken);
        if (!validation.IsValid) throw new RpcException(new(StatusCode.InvalidArgument, "Invalid event payload."));
        var envelope = new DeliveryEnvelope(id, payload, CanonicalPayload.Hash(CanonicalPayload.Serialize(payload)));
        IngestionResult result;
        try
        {
            result = await handler.HandleAsync(envelope,
                context.GetHttpContext().User.GetClaim(OpenIddictConstants.Claims.Subject)!, context.CancellationToken);
        }
        catch (Exception exception) when (BackendStorage.IsUnavailable(exception))
        { throw new RpcException(new(StatusCode.Unavailable, "Persistence is temporarily unavailable.")); }
        if (result.Outcome is IngestionOutcome.Forbidden or IngestionOutcome.Conflict)
            LogIngestionRefused(logger, result.Outcome,
                context.GetHttpContext().User.GetClaim(OpenIddictConstants.Claims.Subject)!);
        return ReceiptFor(result);
    }

    private static EventReceipt ReceiptFor(IngestionResult result)
    {
        if (result.Receipt is not { } receipt)
            throw new RpcException(new(result.Outcome switch
            {
                IngestionOutcome.Forbidden => StatusCode.PermissionDenied,
                IngestionOutcome.Conflict => StatusCode.AlreadyExists,
                _ => StatusCode.InvalidArgument
            }, "Event ingestion was rejected."));
        return ProtobufEventMapping.ToProtobufReceipt(receipt);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "gRPC ingestion {Outcome} for agent {AgentId}.")]
    private static partial void LogIngestionRefused(ILogger logger, IngestionOutcome outcome, string agentId);
}
