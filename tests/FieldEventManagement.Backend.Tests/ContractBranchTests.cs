using FieldEventManagement.Contracts;
using FieldEventManagement.Contracts.Grpc;

namespace FieldEventManagement.Backend.Tests;

[Trait("TestType", "Unit")]
public sealed class ContractBranchTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Room 4")]
    public void OptionalProtobufTextPreservesAbsentEmptyAndPopulatedValues(string? text)
    {
        var payload = Valid() with { Description = text, LocationLabel = text };
        var wire = ProtobufEventMapping.ToProtobuf(new(Guid.CreateVersion7(), payload, ""));
        Assert.Equal(text is not null, wire.HasDescription);
        Assert.Equal(text is not null, wire.HasLocationLabel);
        Assert.Equal(payload, ProtobufEventMapping.ToPayload(wire));
        Assert.Equal(CanonicalPayload.Serialize(payload), CanonicalPayload.Serialize(ProtobufEventMapping.ToPayload(wire)));
    }

    [Theory]
    [InlineData("source-null", "SourceId")]
    [InlineData("external-null", "ExternalEventId")]
    [InlineData("external-space", "ExternalEventId")]
    [InlineData("longitude-precision", "Longitude")]
    public void ValidationRejectsEachMissingIdentifierAndCoordinatePrecisionBranch(string fault, string property)
    {
        var payload = fault switch
        {
            "source-null" => Valid() with { SourceId = null! },
            "external-null" => Valid() with { ExternalEventId = null! },
            "external-space" => Valid() with { ExternalEventId = " invalid " },
            _ => Valid() with { Latitude = 1m, Longitude = 1.0000001m }
        };
        var result = new EventPayloadValidator().Validate(payload);
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.PropertyName == property);
    }

    [Theory]
    [InlineData("accepted-format")]
    [InlineData("accepted-mismatch")]
    [InlineData("event-format")]
    [InlineData("empty-event")]
    [InlineData("unknown-disposition")]
    public void InvalidReceiptIdentityOrDispositionCannotAcknowledgeDelivery(string fault)
    {
        var message = Guid.CreateVersion7();
        var receipt = ProtobufEventMapping.ToProtobufReceipt(BackendReceipt.Create(
            Guid.NewGuid(), message, DateTimeOffset.UtcNow, IngestionReceiptDisposition.Created));
        switch (fault)
        {
            case "accepted-format": receipt.AcceptedMessageId = "invalid"; break;
            case "accepted-mismatch": receipt.AcceptedMessageId = Guid.NewGuid().ToString(); break;
            case "event-format": receipt.EventId = "invalid"; break;
            case "empty-event": receipt.EventId = Guid.Empty.ToString(); break;
            default: receipt.Disposition = (ReceiptDisposition)99; break;
        }
        Assert.False(ProtobufEventMapping.IsValidReceipt(receipt, message));
    }

    private static EventPayload Valid() => new()
    {
        SchemaVersion = 1,
        SourceId = "source",
        ExternalEventId = "external",
        Type = "alarm",
        Title = "Branch coverage event",
        Priority = EventPriority.Normal,
        OccurredAtUtc = "2026-12-05T10:00:00Z"
    };
}
