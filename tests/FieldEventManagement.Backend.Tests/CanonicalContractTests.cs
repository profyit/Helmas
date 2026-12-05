using System.Text.Json;
using FieldEventManagement.Contracts;
using Google.Protobuf;

namespace FieldEventManagement.Backend.Tests;

[Trait("TestType", "Unit")]
public sealed class CanonicalContractTests
{
    [Theory]
    [InlineData("2026-12-05T10:15:00Z", "2026-12-05T10:15:00Z")]
    [InlineData("2026-12-05T12:15:00+02:00", "2026-12-05T10:15:00Z")]
    [InlineData("2026-12-05T08:15:00-02:00", "2026-12-05T10:15:00Z")]
    [InlineData("2026-12-05T10:15:00.1Z", "2026-12-05T10:15:00.1Z")]
    [InlineData("2026-12-05T10:15:00.12Z", "2026-12-05T10:15:00.12Z")]
    [InlineData("2026-12-05T10:15:00.123Z", "2026-12-05T10:15:00.123Z")]
    public void TimestampsPreserveTheirExplicitOffsetAndMillisecondInstant(string value, string utc)
    {
        Assert.True(EventPayloadValidator.TryTimestamp(value, out var timestamp));
        Assert.Equal(DateTimeOffset.Parse(utc, System.Globalization.CultureInfo.InvariantCulture), timestamp.ToUniversalTime());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("short")]
    [InlineData("2026-12-05T10:15:00")]
    [InlineData("2026-12-05T10:15:00+0200")]
    [InlineData("2026-12-05T10:15:00*02:00")]
    [InlineData("2026-12-05T10:15:00.1234Z")]
    [InlineData("2026-02-30T10:15:00Z")]
    public void TimestampsRejectAmbiguousOffsetsInvalidDatesAndExcessPrecision(string? value) =>
        Assert.False(EventPayloadValidator.TryTimestamp(value, out _));

    [Fact]
    public void BackendIndependentlyRecalculatesSharedCanonicalVectors()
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
            var json = CanonicalPayload.Serialize(payload);
            Assert.Equal(vector.GetProperty("hash").GetString(), CanonicalPayload.Hash(json));
            var wire = ProtobufEventMapping.ToProtobuf(new(Guid.CreateVersion7(), payload, ""));
            var received = FieldEventManagement.Contracts.Grpc.EventEnvelope.Parser.ParseFrom(wire.ToByteArray());
            Assert.Equal(json, CanonicalPayload.Serialize(ProtobufEventMapping.ToPayload(received)));
        }
    }
}
