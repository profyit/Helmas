using FieldEventManagement.Backend.Authentication;
using FieldEventManagement.Contracts;
using FieldEventManagement.Contracts.Grpc;
using Grpc.Core;
using Microsoft.AspNetCore.Authorization;
using OpenIddict.Abstractions;

namespace FieldEventManagement.Backend.Features.Ingestion;

[Authorize(Policy = AuthPolicies.Machine)]
public sealed class IngestionGrpcService(EventIngestionService handler) : Contracts.Grpc.Ingestion.IngestionBase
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
        catch (Exception exception) when (exception is Microsoft.Data.SqlClient.SqlException
            or Microsoft.EntityFrameworkCore.DbUpdateException or Microsoft.EntityFrameworkCore.Storage.RetryLimitExceededException)
        { throw new RpcException(new(StatusCode.Unavailable, "Persistence is temporarily unavailable.")); }
        if (result.Receipt is not { } receipt)
            throw new RpcException(new(result.Outcome switch
            {
                IngestionOutcome.Forbidden => StatusCode.PermissionDenied,
                IngestionOutcome.Conflict => StatusCode.AlreadyExists,
                _ => StatusCode.InvalidArgument
            }, "Event ingestion was rejected."));
        return new()
        {
            EventId = receipt.EventId.ToString(),
            AcceptedMessageId = receipt.AcceptedMessageId.ToString(),
            PersistedAtUtc = receipt.PersistedAtUtc.ToUniversalTime().ToString(ProtobufEventMapping.ReceiptTimestampFormat, System.Globalization.CultureInfo.InvariantCulture),
            Disposition = result.Outcome == IngestionOutcome.Created ? ReceiptDisposition.Created : ReceiptDisposition.AlreadyAccepted
        };
    }
}
