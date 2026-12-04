using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FieldEventManagement.Backend.Persistence;
using FieldEventManagement.Contracts;
using FieldEventManagement.Contracts.Grpc;
using Google.Protobuf;
using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

namespace FieldEventManagement.Backend.Tests.Integration;

[Trait("Category", "Integration")]
[Trait("TestType", "Integration")]
public sealed class GrpcIngestionTests(SqlAuthenticationFixture fixture) : IClassFixture<SqlAuthenticationFixture>
{
    [Fact]
    public async Task ProductionGrpcCreatesAndReplaysOneDurableEventAndRejectsConflictingContent()
    {
        using var http = fixture.Browser();
        var credentials = await MachineHeadersAsync(http);
        using var channel = GrpcChannel.ForAddress(SqlAuthenticationFixture.Issuer, new() { HttpHandler = fixture.Factory.Server.CreateHandler() });
        var envelope = Envelope();
        var created = await SubmitAsync(channel, envelope, credentials);
        Assert.Equal(ReceiptDisposition.Created, created.Disposition);
        Assert.Equal(envelope.MessageId, created.AcceptedMessageId);
        Assert.NotEqual(Guid.Empty, Guid.Parse(created.EventId));
        var replay = await SubmitAsync(channel, envelope, credentials);
        Assert.Equal(ReceiptDisposition.AlreadyAccepted, replay.Disposition);
        Assert.Equal(created.EventId, replay.EventId);
        Assert.Equal(created.PersistedAtUtc, replay.PersistedAtUtc);
        var conflicting = envelope.Clone(); conflicting.Title = "Different field report";
        var error = await Assert.ThrowsAsync<RpcException>(async () => await SubmitAsync(channel, conflicting, credentials));
        Assert.Equal(StatusCode.AlreadyExists, error.StatusCode);
        await using var database = fixture.Database.CreateContext();
        var id = Guid.Parse(created.EventId);
        Assert.Single(await database.Events.Where(value => value.MessageId == Guid.Parse(envelope.MessageId)).ToArrayAsync(CancellationToken.None));
        Assert.Single(await database.EventHistory.Where(value => value.EventId == id).ToArrayAsync(CancellationToken.None));
        Assert.Single(await database.UserNotifications.Where(value => value.EventId == id).ToArrayAsync(CancellationToken.None));
    }

    [Theory]
    [InlineData("message-format")]
    [InlineData("non-v7-message")]
    [InlineData("priority")]
    [InlineData("timestamp")]
    [InlineData("title")]
    [InlineData("missing-coordinate")]
    public async Task InvalidGrpcInputIsRejectedBeforePersistingAnEvent(string fault)
    {
        using var http = fixture.Browser();
        var credentials = await MachineHeadersAsync(http);
        using var channel = GrpcChannel.ForAddress(SqlAuthenticationFixture.Issuer, new() { HttpHandler = fixture.Factory.Server.CreateHandler() });
        var envelope = Envelope();
        switch (fault)
        {
            case "message-format": envelope.MessageId = "invalid"; break;
            case "non-v7-message": envelope.MessageId = Guid.NewGuid().ToString(); break;
            case "priority": envelope.Priority = (Priority)99; break;
            case "timestamp": envelope.OccurredAtUtc = "invalid"; break;
            case "title": envelope.Title = ""; break;
            case "missing-coordinate": envelope.LatitudeMicrodegrees = 1000000; break;
            default: throw new ArgumentOutOfRangeException(nameof(fault));
        }
        var error = await Assert.ThrowsAsync<RpcException>(async () => await SubmitAsync(channel, envelope, credentials));
        Assert.Equal(StatusCode.InvalidArgument, error.StatusCode);
        await using var database = fixture.Database.CreateContext();
        Assert.False(await database.Events.AnyAsync(value => value.SourceId == envelope.SourceId
            && value.ExternalEventId == envelope.ExternalEventId, CancellationToken.None));
    }

    [Fact]
    public async Task MissingCredentialsAndUngrantableSourceCannotIngest()
    {
        using var http = fixture.Browser();
        var credentials = await MachineHeadersAsync(http);
        using var channel = GrpcChannel.ForAddress(SqlAuthenticationFixture.Issuer, new() { HttpHandler = fixture.Factory.Server.CreateHandler() });
        var envelope = Envelope();
        var anonymous = await Assert.ThrowsAsync<RpcException>(async () => await SubmitAsync(channel, envelope));
        Assert.Equal(StatusCode.Unauthenticated, anonymous.StatusCode);
        envelope.SourceId = "not-granted";
        var forbidden = await Assert.ThrowsAsync<RpcException>(async () => await SubmitAsync(channel, envelope, credentials));
        Assert.Equal(StatusCode.PermissionDenied, forbidden.StatusCode);
        await using var database = fixture.Database.CreateContext();
        Assert.False(await database.Events.AnyAsync(value => value.ExternalEventId == envelope.ExternalEventId, CancellationToken.None));
    }

    [Fact]
    public async Task ExhaustedSqlRetryIsMappedToUnavailableWithoutExposingProviderDetails()
    {
        var failure = new FailSourceGrantRead();
        await using var factory = fixture.Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddDbContext<AppDbContext>(options => options.AddInterceptors(failure))));
        using var http = factory.CreateClient(new() { BaseAddress = new(SqlAuthenticationFixture.Issuer) });
        var credentials = await MachineHeadersAsync(http);
        using var channel = GrpcChannel.ForAddress(SqlAuthenticationFixture.Issuer, new() { HttpHandler = factory.Server.CreateHandler() });
        var error = await Assert.ThrowsAsync<RpcException>(async () => await SubmitAsync(channel, Envelope(), credentials));
        Assert.Equal(StatusCode.Unavailable, error.StatusCode);
        Assert.Equal("Persistence is temporarily unavailable.", error.Status.Detail);
        Assert.Equal(1, failure.Failures);
    }

    private static readonly Method<EventEnvelope, EventReceipt> SubmitMethod = new(MethodType.Unary,
        Ingestion.Descriptor.FullName, "SubmitEvent",
        Marshallers.Create(value => value.ToByteArray(), EventEnvelope.Parser.ParseFrom),
        Marshallers.Create(value => value.ToByteArray(), EventReceipt.Parser.ParseFrom));

    private static async Task<EventReceipt> SubmitAsync(GrpcChannel channel, EventEnvelope envelope, Metadata? headers = null)
    {
        using var call = channel.CreateCallInvoker().AsyncUnaryCall(SubmitMethod, null,
            new CallOptions(headers, deadline: DateTime.UtcNow.AddSeconds(20)), envelope);
        return await call.ResponseAsync;
    }

    private EventEnvelope Envelope() => new()
    {
        MessageId = Guid.CreateVersion7().ToString(),
        SourceId = fixture.Database.Demo.SourceId,
        ExternalEventId = Guid.NewGuid().ToString(),
        SchemaVersion = 1,
        Type = "alarm",
        Title = "gRPC field event",
        Priority = Priority.Normal,
        OccurredAtUtc = "2026-12-04T10:20:30.000Z"
    };

    private async Task<Metadata> MachineHeadersAsync(HttpClient http)
    {
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "client_credentials",
            ["scope"] = "events.ingest",
            ["client_id"] = fixture.Database.Demo.AgentClientId,
            ["client_secret"] = fixture.Database.Demo.AgentClientSecret
        });
        using var response = await http.PostAsync("/connect/token", form, CancellationToken.None);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var tokens = await response.Content.ReadFromJsonAsync<JsonElement>(CancellationToken.None);
        return new() { { "authorization", "Bearer " + tokens.GetProperty("access_token").GetString() } };
    }

    private sealed class FailSourceGrantRead : DbCommandInterceptor
    {
        public int Failures { get; private set; }
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData,
            InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            if (command.CommandText.Contains("[AgentSourceGrants]", StringComparison.Ordinal))
            {
                Failures++;
                throw new RetryLimitExceededException("private-provider-detail");
            }
            return ValueTask.FromResult(result);
        }
    }
}
