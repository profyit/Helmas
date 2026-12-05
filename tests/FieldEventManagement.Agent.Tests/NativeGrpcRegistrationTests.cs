using System.Buffers.Binary;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FieldEventManagement.Agent.Configuration;
using FieldEventManagement.Agent.Delivery;
using FieldEventManagement.Contracts;
using FieldEventManagement.Contracts.Grpc;
using Google.Protobuf;
using Grpc.Health.V1;
using Microsoft.Extensions.DependencyInjection;

namespace FieldEventManagement.Agent.Tests;

[Trait("TestType", "Component")]
public sealed class NativeGrpcRegistrationTests
{
    [Fact]
    public async Task NativeGrpcSuccessWithAnInvalidReceiptDoesNotAcknowledgeDelivery()
    {
        await using var factory = new AgentTestApplication();
        using var host = factory.CreateClient();
        var payload = CanonicalPayloadTests.Valid();
        var envelope = new DeliveryEnvelope(Guid.CreateVersion7(), payload, CanonicalPayload.Hash(CanonicalPayload.Serialize(payload)));
        var calls = 0;
        factory.BackendResponse = (_, _) =>
        {
            calls++;
            return Task.FromResult(Response(new EventReceipt
            {
                EventId = Guid.NewGuid().ToString(),
                AcceptedMessageId = Guid.NewGuid().ToString(),
                PersistedAtUtc = "2026-12-05T10:00:00.000Z",
                Disposition = ReceiptDisposition.Created
            }));
        };
        await using var scope = factory.Services.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<GrpcEventTransport>().DeliverAsync(envelope, CancellationToken.None);
        Assert.Equal(DeliveryDisposition.Retry, result.Disposition);
        Assert.Equal("invalid-receipt", result.ErrorCode);
        Assert.Equal(1, calls);
    }
    [Theory]
    [InlineData(DeliveryTransport.Grpc)]
    [InlineData(DeliveryTransport.Rest)]
    public async Task RegisteredDeliveryTransportsUseBearerMetadataAndPreserveTheEventContract(DeliveryTransport transport)
    {
        await using var factory = new AgentTestApplication { UseRegisteredQueueTransport = true, Transport = transport };
        using var host = factory.CreateClient();
        var payload = CanonicalPayloadTests.Valid();
        var envelope = new DeliveryEnvelope(Guid.CreateVersion7(), payload, CanonicalPayload.Hash(CanonicalPayload.Serialize(payload)));
        var calls = 0;
        factory.BackendResponse = async (request, token) =>
        {
            calls++;
            Assert.Equal("Bearer", request.Headers.Authorization!.Scheme);
            Assert.Equal("fixture-token-1", request.Headers.Authorization.Parameter);
            if (request.RequestUri!.AbsolutePath == "/api/v1/ingestion/events")
            {
                var received = await request.Content!.ReadFromJsonAsync<DeliveryEnvelope>(token);
                Assert.Equal(envelope, received);
                return new HttpResponseMessage(HttpStatusCode.Created)
                {
                    Content = JsonContent.Create(BackendReceipt.Create(Guid.NewGuid(), envelope.MessageId,
                        DateTimeOffset.UtcNow, IngestionReceiptDisposition.Created))
                };
            }
            IMessage reply;
            if (request.RequestUri!.AbsolutePath.EndsWith("/Check", StringComparison.Ordinal))
                reply = new HealthCheckResponse { Status = HealthCheckResponse.Types.ServingStatus.Serving };
            else
            {
                Assert.EndsWith("/SubmitEvent", request.RequestUri.AbsolutePath, StringComparison.Ordinal);
                var body = await request.Content!.ReadAsByteArrayAsync(token);
                var received = EventEnvelope.Parser.ParseFrom(body.AsSpan(5));
                Assert.Equal(envelope.MessageId.ToString(), received.MessageId);
                Assert.Equal(payload.Title, received.Title);
                Assert.Equal(payload.SourceId, received.SourceId);
                reply = new EventReceipt
                {
                    EventId = Guid.NewGuid().ToString(),
                    AcceptedMessageId = envelope.MessageId.ToString(),
                    PersistedAtUtc = "2026-12-05T10:00:00.000Z",
                    Disposition = ReceiptDisposition.Created
                };
            }
            return Response(reply);
        };
        await using var scope = factory.Services.CreateAsyncScope();
        var health = scope.ServiceProvider.GetRequiredService<Grpc.Health.V1.Health.HealthClient>();
        Assert.Equal(HealthCheckResponse.Types.ServingStatus.Serving,
            (await health.CheckAsync(new HealthCheckRequest(), cancellationToken: CancellationToken.None)).Status);
        Assert.Equal(DeliveryDisposition.Delivered,
            (await scope.ServiceProvider.GetRequiredService<IEventTransport>().DeliverAsync(envelope, CancellationToken.None)).Disposition);
        Assert.Equal(2, calls);
        Assert.Equal(1, factory.TokenRequests);
    }

    private static HttpResponseMessage Response(IMessage reply)
    {
        var bytes = reply.ToByteArray();
        var frame = new byte[bytes.Length + 5];
        BinaryPrimitives.WriteInt32BigEndian(frame.AsSpan(1, 4), bytes.Length);
        bytes.CopyTo(frame, 5);
        var response = new HttpResponseMessage(HttpStatusCode.OK) { Version = HttpVersion.Version20, Content = new ByteArrayContent(frame) };
        response.Content.Headers.ContentType = new MediaTypeHeaderValue("application/grpc");
        response.TrailingHeaders.Add("grpc-status", "0");
        return response;
    }
}
