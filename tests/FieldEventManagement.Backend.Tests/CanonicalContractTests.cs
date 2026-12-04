using System.Text.Json;
using FieldEventManagement.Contracts;
using Google.Protobuf;

namespace FieldEventManagement.Backend.Tests;

[Trait("TestType", "Unit")]
public sealed class CanonicalContractTests
{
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
