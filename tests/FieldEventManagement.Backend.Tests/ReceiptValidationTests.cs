using FieldEventManagement.Contracts;
using FieldEventManagement.Contracts.Grpc;

namespace FieldEventManagement.Backend.Tests;

[Trait("TestType", "Unit")]
public sealed class ReceiptValidationTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(99)]
    public void UndefinedDispositionCannotCreateASuccessReceipt(int disposition)
    {
        var error = Assert.Throws<ArgumentOutOfRangeException>(() => BackendReceipt.Create(
            EventId, MessageId, DateTimeOffset.UtcNow, (IngestionReceiptDisposition)disposition));
        Assert.Equal("disposition", error.ParamName);
    }

    private static readonly Guid MessageId = Guid.Parse("019b0000-0000-7000-8000-000000000001");
    private static readonly Guid EventId = Guid.Parse("019b0000-0000-7000-8000-000000000002");

    [Theory]
    [InlineData(ReceiptDisposition.Created, "2026-12-04T10:20:30.0000000+00:00")]
    [InlineData(ReceiptDisposition.AlreadyAccepted, "2026-12-04T10:20:30.000Z")]
    public void PublishedReceiptFormsAreAccepted(ReceiptDisposition disposition, string timestamp)
    {
        var receipt = Valid(); receipt.Disposition = disposition; receipt.PersistedAtUtc = timestamp;
        Assert.True(ProtobufEventMapping.IsValidReceipt(receipt, MessageId));
    }

    [Theory]
    [InlineData("message-format")]
    [InlineData("message-mismatch")]
    [InlineData("event-format")]
    [InlineData("empty-event")]
    [InlineData("missing-time")]
    [InlineData("invalid-time")]
    [InlineData("unspecified-disposition")]
    [InlineData("unknown-disposition")]
    public void InvalidAcknowledgementsCannotCompleteDelivery(string fault)
    {
        var receipt = Valid();
        switch (fault)
        {
            case "message-format": receipt.AcceptedMessageId = "invalid"; break;
            case "message-mismatch": receipt.AcceptedMessageId = EventId.ToString(); break;
            case "event-format": receipt.EventId = "invalid"; break;
            case "empty-event": receipt.EventId = Guid.Empty.ToString(); break;
            case "missing-time": receipt.PersistedAtUtc = ""; break;
            case "invalid-time": receipt.PersistedAtUtc = "2026-99-99"; break;
            case "unspecified-disposition": receipt.Disposition = 0; break;
            case "unknown-disposition": receipt.Disposition = (ReceiptDisposition)99; break;
            default: throw new ArgumentOutOfRangeException(nameof(fault));
        }
        Assert.False(ProtobufEventMapping.IsValidReceipt(receipt, MessageId));
    }

    [Theory]
    [InlineData(IngestionReceiptDisposition.Created, ReceiptDisposition.Created)]
    [InlineData(IngestionReceiptDisposition.AlreadyAccepted, ReceiptDisposition.AlreadyAccepted)]
    public void ServerReceiptMappingPreservesIdentityAndUtcInstant(IngestionReceiptDisposition input, ReceiptDisposition expected)
    {
        var time = new DateTimeOffset(2026, 12, 4, 12, 20, 30, TimeSpan.FromHours(2));
        var receipt = ProtobufEventMapping.ToProtobufReceipt(BackendReceipt.Create(EventId, MessageId, time, input));
        Assert.Equal(EventId.ToString(), receipt.EventId);
        Assert.Equal(MessageId.ToString(), receipt.AcceptedMessageId);
        Assert.Equal("2026-12-04T10:20:30.0000000+00:00", receipt.PersistedAtUtc);
        Assert.Equal(expected, receipt.Disposition);
    }

    [Fact]
    public void UnknownServerDispositionIsRejectedInsteadOfBecomingSuccess() => Assert.Throws<ArgumentException>(() =>
        ProtobufEventMapping.ToProtobufReceipt(new(EventId, MessageId, DateTimeOffset.UtcNow, "invalid")));

    private static EventReceipt Valid() => new()
    {
        AcceptedMessageId = MessageId.ToString(),
        EventId = EventId.ToString(),
        PersistedAtUtc = "2026-12-04T10:20:30.0000000+00:00",
        Disposition = ReceiptDisposition.Created
    };
}
