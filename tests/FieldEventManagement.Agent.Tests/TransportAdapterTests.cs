using System.Net;
using System.Net.Http.Json;
using FieldEventManagement.Agent.Authentication;
using FieldEventManagement.Agent.Configuration;
using FieldEventManagement.Agent.Delivery;
using FieldEventManagement.Contracts;
using FieldEventManagement.Contracts.Grpc;
using Grpc.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace FieldEventManagement.Agent.Tests;

[Trait("TestType", "Component")]
public sealed class TransportAdapterTests
{
    [Theory]
    [InlineData(200, DeliveryDisposition.Delivered)]
    [InlineData(400, DeliveryDisposition.DeadLetter)]
    [InlineData(403, DeliveryDisposition.DeadLetter)]
    [InlineData(409, DeliveryDisposition.DeadLetter)]
    [InlineData(408, DeliveryDisposition.Retry)]
    [InlineData(429, DeliveryDisposition.Retry)]
    [InlineData(500, DeliveryDisposition.Retry)]
    [InlineData(503, DeliveryDisposition.Retry)]
    public async Task RestUsesMachineBearerEquivalentPayloadAndExpectedOutcome(int status, DeliveryDisposition expected)
    {
        await using var factory = new AgentTestApplication();
        using var host = factory.CreateClient();
        var payload = CanonicalPayloadTests.Valid() with { Latitude = 32.123456m, Longitude = 34.5m };
        var envelope = new DeliveryEnvelope(Guid.CreateVersion7(), payload, CanonicalPayload.Hash(CanonicalPayload.Serialize(payload)));
        factory.BackendResponse = async (request, cancellationToken) =>
        {
            Assert.Equal("/api/v1/ingestion/events", request.RequestUri!.AbsolutePath);
            Assert.Equal("Bearer", request.Headers.Authorization!.Scheme);
            var received = await request.Content!.ReadFromJsonAsync<DeliveryEnvelope>(cancellationToken);
            Assert.Equal(envelope, received);
            var response = new HttpResponseMessage((HttpStatusCode)status)
            { Content = JsonContent.Create(new BackendReceipt(Guid.CreateVersion7(), envelope.MessageId, DateTimeOffset.UtcNow, "created")) };
            if (status == 429) response.Headers.RetryAfter = new(TimeSpan.FromSeconds(12));
            return response;
        };
        await using var scope = factory.Services.CreateAsyncScope();
        var transport = scope.ServiceProvider.GetRequiredService<RestEventTransport>();
        var result = await transport.DeliverAsync(envelope, CancellationToken.None);
        Assert.Equal(expected, result.Disposition);
        if (status == 429) Assert.Equal(TimeSpan.FromSeconds(12), result.RetryAfter);
        Assert.Equal(1, factory.TokenRequests);
    }

    [Fact]
    public async Task RestRefreshesUnauthorizedMachineTokenOnceAndRejectsAnInvalidSuccessReceipt()
    {
        await using var factory = new AgentTestApplication();
        using var host = factory.CreateClient();
        var calls = 0;
        factory.BackendResponse = (request, _) =>
        {
            calls++;
            Assert.Equal("fixture-token-" + calls, request.Headers.Authorization!.Parameter);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized));
        };
        await using var scope = factory.Services.CreateAsyncScope();
        var transport = scope.ServiceProvider.GetRequiredService<RestEventTransport>();
        var envelope = Envelope();
        Assert.Equal(DeliveryDisposition.DeadLetter, (await transport.DeliverAsync(envelope, CancellationToken.None)).Disposition);
        Assert.Equal(2, calls);
        Assert.Equal(2, factory.TokenRequests);
        factory.BackendResponse = (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        { Content = JsonContent.Create(new BackendReceipt(Guid.CreateVersion7(), Guid.NewGuid(), DateTimeOffset.UtcNow, "created")) });
        Assert.Equal("invalid-receipt", (await transport.DeliverAsync(envelope, CancellationToken.None)).ErrorCode);
    }

    [Theory]
    [InlineData(StatusCode.OK, DeliveryDisposition.Delivered)]
    [InlineData(StatusCode.Unavailable, DeliveryDisposition.Retry)]
    [InlineData(StatusCode.DeadlineExceeded, DeliveryDisposition.Retry)]
    [InlineData(StatusCode.ResourceExhausted, DeliveryDisposition.Retry)]
    [InlineData(StatusCode.Aborted, DeliveryDisposition.Retry)]
    [InlineData(StatusCode.Internal, DeliveryDisposition.Retry)]
    [InlineData(StatusCode.Unknown, DeliveryDisposition.Retry)]
    [InlineData(StatusCode.InvalidArgument, DeliveryDisposition.DeadLetter)]
    [InlineData(StatusCode.AlreadyExists, DeliveryDisposition.DeadLetter)]
    [InlineData(StatusCode.PermissionDenied, DeliveryDisposition.DeadLetter)]
    public async Task GrpcPassesEquivalentContractDeadlineCancellationAndClassifiesResults(StatusCode status, DeliveryDisposition expected)
    {
        await using var factory = new AgentTestApplication();
        using var host = factory.CreateClient();
        var envelope = Envelope();
        var invoker = new ControlledInvoker((request, options) =>
        {
            Assert.Equal(envelope.MessageId.ToString(), request.MessageId);
            Assert.Equal(CanonicalPayload.Serialize(envelope.Payload), CanonicalPayload.Serialize(ProtobufEventMapping.ToPayload(request)));
            Assert.NotNull(options.Deadline);
            Assert.True(options.Deadline > DateTime.UtcNow);
            Assert.True(options.CancellationToken.CanBeCanceled);
            if (status != StatusCode.OK) throw new RpcException(new Status(status, "fixture"), new Metadata { { "retry-after", "9" } });
            return Receipt(envelope.MessageId);
        });
        var transport = new GrpcEventTransport(new FieldEventManagement.Contracts.Grpc.Ingestion.IngestionClient(invoker),
            factory.Services.GetRequiredService<MachineTokenCache>(), factory.Services.GetRequiredService<IOptions<DeliveryOptions>>(), TimeProvider.System);
        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var result = await transport.DeliverAsync(envelope, cancellation.Token);
        Assert.Equal(expected, result.Disposition);
        if (status == StatusCode.ResourceExhausted) Assert.Equal(TimeSpan.FromSeconds(9), result.RetryAfter);
        Assert.Equal(1, invoker.Calls);
    }

    [Fact]
    public async Task GrpcRetriesAuthenticationOnlyOnceAndCancellationPropagates()
    {
        await using var factory = new AgentTestApplication();
        using var host = factory.CreateClient();
        var invoker = new ControlledInvoker((_, _) => throw new RpcException(new Status(StatusCode.Unauthenticated, "fixture")));
        var transport = new GrpcEventTransport(new FieldEventManagement.Contracts.Grpc.Ingestion.IngestionClient(invoker),
            factory.Services.GetRequiredService<MachineTokenCache>(), factory.Services.GetRequiredService<IOptions<DeliveryOptions>>(), TimeProvider.System);
        Assert.Equal(DeliveryDisposition.DeadLetter, (await transport.DeliverAsync(Envelope(), CancellationToken.None)).Disposition);
        Assert.Equal(2, invoker.Calls);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var cancelled = new ControlledInvoker((_, _) => throw new RpcException(new Status(StatusCode.Cancelled, "fixture")));
        transport = new(new FieldEventManagement.Contracts.Grpc.Ingestion.IngestionClient(cancelled),
            factory.Services.GetRequiredService<MachineTokenCache>(), factory.Services.GetRequiredService<IOptions<DeliveryOptions>>(), TimeProvider.System);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => transport.DeliverAsync(Envelope(), cancellation.Token));
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("invalid", null)]
    [InlineData("0", null)]
    [InlineData("-1", null)]
    [InlineData("2147483648", null)]
    [InlineData("17", 17)]
    public async Task GrpcPreservesOnlyPositiveIntegerRetryHints(string? hint, int? expectedSeconds)
    {
        await using var factory = new AgentTestApplication();
        using var host = factory.CreateClient();
        var trailers = new Metadata();
        if (hint is not null) trailers.Add("retry-after", hint);
        var invoker = new ControlledInvoker((_, _) => throw new RpcException(new Status(StatusCode.Unavailable, "fixture"), trailers));
        var transport = new GrpcEventTransport(new FieldEventManagement.Contracts.Grpc.Ingestion.IngestionClient(invoker),
            factory.Services.GetRequiredService<MachineTokenCache>(), factory.Services.GetRequiredService<IOptions<DeliveryOptions>>(), TimeProvider.System);
        var result = await transport.DeliverAsync(Envelope(), CancellationToken.None);
        Assert.Equal(DeliveryDisposition.Retry, result.Disposition);
        Assert.Equal("grpc-Unavailable", result.ErrorCode);
        Assert.Equal(expectedSeconds is { } seconds ? TimeSpan.FromSeconds(seconds) : (TimeSpan?)null, result.RetryAfter);
        Assert.Equal(1, invoker.Calls);
    }

    private static DeliveryEnvelope Envelope()
    {
        var payload = CanonicalPayloadTests.Valid();
        return new(Guid.CreateVersion7(), payload, CanonicalPayload.Hash(CanonicalPayload.Serialize(payload)));
    }
    private static EventReceipt Receipt(Guid messageId) => new()
    {
        EventId = Guid.CreateVersion7().ToString(),
        AcceptedMessageId = messageId.ToString(),
        PersistedAtUtc = DateTimeOffset.UtcNow.ToString(CanonicalPayload.TimestampFormat, System.Globalization.CultureInfo.InvariantCulture),
        Disposition = ReceiptDisposition.Created
    };

    private sealed class ControlledInvoker(Func<EventEnvelope, CallOptions, EventReceipt> respond) : CallInvoker
    {
        public int Calls { get; private set; }
        public override AsyncUnaryCall<TResponse> AsyncUnaryCall<TRequest, TResponse>(Method<TRequest, TResponse> method, string? host,
            CallOptions options, TRequest request)
        {
            Calls++;
            Task<TResponse> result;
            try { result = Task.FromResult((TResponse)(object)respond((EventEnvelope)(object)request, options)); }
            catch (RpcException exception) { result = Task.FromException<TResponse>(exception); }
            return new(result, Task.FromResult(new Metadata()), () => Status.DefaultSuccess, () => new Metadata(), () => { });
        }
        public override TResponse BlockingUnaryCall<TRequest, TResponse>(Method<TRequest, TResponse> method, string? host, CallOptions options, TRequest request) => throw new NotSupportedException();
        public override AsyncClientStreamingCall<TRequest, TResponse> AsyncClientStreamingCall<TRequest, TResponse>(Method<TRequest, TResponse> method, string? host, CallOptions options) => throw new NotSupportedException();
        public override AsyncDuplexStreamingCall<TRequest, TResponse> AsyncDuplexStreamingCall<TRequest, TResponse>(Method<TRequest, TResponse> method, string? host, CallOptions options) => throw new NotSupportedException();
        public override AsyncServerStreamingCall<TResponse> AsyncServerStreamingCall<TRequest, TResponse>(Method<TRequest, TResponse> method, string? host, CallOptions options, TRequest request) => throw new NotSupportedException();
    }
}
