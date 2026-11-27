using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FluentValidation;

namespace FieldEventManagement.Contracts;

public static class CanonicalPayload
{
    public const int SchemaVersion = 1;
    public const int CoordinateDecimals = 6;
    public const decimal Microdegrees = 1_000_000m;
    public const string TimestampFormat = "yyyy-MM-dd'T'HH:mm:ss.fff'Z'";
    public static JsonSerializerOptions JsonOptions => JsonSerializerOptions.Web;

    public static string Serialize(EventPayload payload)
    {
        new EventPayloadValidator().ValidateAndThrow(payload);
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            writer.WriteNumber("schemaVersion", payload.SchemaVersion);
            writer.WriteString("sourceId", payload.SourceId);
            writer.WriteString("externalEventId", payload.ExternalEventId);
            writer.WriteString("type", payload.Type);
            writer.WriteString("title", payload.Title);
            writer.WriteString("description", payload.Description);
            writer.WriteString("locationLabel", payload.LocationLabel);
            WriteCoordinate(writer, "latitude", payload.Latitude);
            WriteCoordinate(writer, "longitude", payload.Longitude);
            writer.WriteNumber("priority", (int)payload.Priority);
            EventPayloadValidator.TryTimestamp(payload.OccurredAtUtc, out var timestamp);
            writer.WriteString("occurredAtUtc", timestamp.ToUniversalTime().ToString(TimestampFormat, CultureInfo.InvariantCulture));
            writer.WriteEndObject();
        }
        return Encoding.UTF8.GetString(stream.ToArray());
    }

    public static string Hash(string canonicalJson) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(canonicalJson)));

    private static void WriteCoordinate(Utf8JsonWriter writer, string name, decimal? value)
    {
        writer.WritePropertyName(name);
        if (value is null) writer.WriteNullValue();
        else writer.WriteRawValue(value.Value.ToString("0.######", CultureInfo.InvariantCulture));
    }
}
