using System.Text.Json;
using FieldEventManagement.Contracts;
using FluentValidation;
using Google.Protobuf;

namespace FieldEventManagement.Agent.Tests;

[Trait("TestType", "Unit")]
public sealed class CanonicalPayloadTests
{
    [Fact]
    public void SharedVectorsMatchRestProtobufCanonicalJsonAndFixedHashes()
    {
        using var vectors = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "canonical-v1-vectors.json")));
        foreach (var vector in vectors.RootElement.EnumerateArray())
        {
            var payload = vector.GetProperty("payload").Deserialize<EventPayload>(CanonicalPayload.JsonOptions)!;
            if (vector.TryGetProperty("valid", out var valid) && !valid.GetBoolean())
            {
                Assert.Throws<FluentValidation.ValidationException>(() => CanonicalPayload.Serialize(payload));
                Assert.Throws<FluentValidation.ValidationException>(() => ProtobufEventMapping.ToProtobuf(new(Guid.CreateVersion7(), payload, "")));
                continue;
            }
            var canonical = CanonicalPayload.Serialize(payload);
            Assert.Equal(vector.GetProperty("canonical").GetString(), canonical);
            Assert.Equal(vector.GetProperty("hash").GetString(), CanonicalPayload.Hash(canonical));
            var protobuf = ProtobufEventMapping.ToProtobuf(new(Guid.CreateVersion7(), payload, CanonicalPayload.Hash(canonical)));
            var parsed = FieldEventManagement.Contracts.Grpc.EventEnvelope.Parser.ParseFrom(protobuf.ToByteArray());
            Assert.Equal(canonical, CanonicalPayload.Serialize(ProtobufEventMapping.ToPayload(parsed)));
        }
    }

    [Fact]
    public void OffsetsOmittedNullsAndTrailingDecimalZeroesHaveOneCanonicalIdentity()
    {
        var original = Valid();
        var equivalent = original with { OccurredAtUtc = "2026-11-27T12:15:00+02:00", Latitude = 32.100000m, Longitude = -0.000000m };
        Assert.Equal(CanonicalPayload.Serialize(original with { Latitude = 32.1m, Longitude = 0m }), CanonicalPayload.Serialize(equivalent));
        var omitted = JsonSerializer.Deserialize<EventPayload>("""
            {"schemaVersion":1,"sourceId":"sensor-a","externalEventId":"incident-1","type":"alarm","title":"Pump stopped","priority":2,"occurredAtUtc":"2026-11-27T10:15:00Z"}
            """, CanonicalPayload.JsonOptions)!;
        Assert.Equal(CanonicalPayload.Serialize(original), CanonicalPayload.Serialize(omitted));
        Assert.NotEqual(CanonicalPayload.Serialize(original), CanonicalPayload.Serialize(original with { Description = "" }));
        Assert.NotEqual(CanonicalPayload.Serialize(original), CanonicalPayload.Serialize(original with { Title = " Pump stopped" }));
        Assert.NotEqual(CanonicalPayload.Serialize(original with { Title = "café" }), CanonicalPayload.Serialize(original with { Title = "cafe\u0301" }));
    }

    [Theory]
    [InlineData("2026-11-27T10:15:00")]
    [InlineData("2026-11-27T10:15:00.0001Z")]
    [InlineData("2026-11-27T10:15:00.0000Z")]
    [InlineData("not-a-date")]
    public void AmbiguousOrExcessTimestampPrecisionIsRejected(string timestamp) =>
        Assert.Throws<ValidationException>(() => CanonicalPayload.Serialize(Valid() with { OccurredAtUtc = timestamp }));

    [Fact]
    public void InvalidSchemasEnumsIdentifiersAndCoordinateDomainsAreRejected()
    {
        EventPayload[] invalid = [Valid() with { SchemaVersion = 2 }, Valid() with { Priority = 0 },
            Valid() with { SourceId = " source" }, Valid() with { ExternalEventId = "id " },
            Valid() with { Latitude = 0m }, Valid() with { Latitude = 90.000001m, Longitude = 0m },
            Valid() with { Latitude = 0.0000001m, Longitude = 0m }, Valid() with { Longitude = 180.000001m, Latitude = 0m },
            Valid() with { Title = new string('x', IngestionLimits.Title + 1) }];
        foreach (var payload in invalid)
        {
            Assert.Throws<ValidationException>(() => CanonicalPayload.Serialize(payload));
            Assert.Throws<ValidationException>(() => ProtobufEventMapping.ToProtobuf(new(Guid.CreateVersion7(), payload, "")));
        }
    }

    [Fact]
    public void UnsupportedProtobufValuesAreRejectedAfterDecoding()
    {
        var wire = ProtobufEventMapping.ToProtobuf(new(Guid.CreateVersion7(), Valid(), ""));
        var schema = wire.Clone(); schema.SchemaVersion = 2;
        var priority = wire.Clone(); priority.Priority = (FieldEventManagement.Contracts.Grpc.Priority)99;
        var coordinate = wire.Clone(); coordinate.LatitudeMicrodegrees = 90_000_001; coordinate.LongitudeMicrodegrees = 0;
        var partial = wire.Clone(); partial.LatitudeMicrodegrees = 0;
        foreach (var invalid in new[] { schema, priority, coordinate, partial })
            Assert.Throws<ValidationException>(() => CanonicalPayload.Serialize(ProtobufEventMapping.ToPayload(invalid)));
    }

    internal static EventPayload Valid() => new()
    {
        SchemaVersion = 1,
        SourceId = "sensor-a",
        ExternalEventId = "incident-1",
        Type = "alarm",
        Title = "Pump stopped",
        Priority = EventPriority.Normal,
        OccurredAtUtc = "2026-11-27T10:15:00Z"
    };
}
