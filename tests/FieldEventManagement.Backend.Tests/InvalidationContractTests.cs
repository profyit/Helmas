using System.Text.Json;
using FieldEventManagement.Backend.Features.Realtime;

namespace FieldEventManagement.Backend.Tests;

[Trait("TestType", "Unit")]
public sealed class InvalidationContractTests
{
    [Theory]
    [InlineData("1", InvalidationKind.EventCreated)]
    [InlineData("2", InvalidationKind.EventChanged)]
    [InlineData("3", InvalidationKind.AvailableEventsChanged)]
    [InlineData("\"EventCreated\"", InvalidationKind.EventCreated)]
    [InlineData("\"EventChanged\"", InvalidationKind.EventChanged)]
    [InlineData("\"AvailableEventsChanged\"", InvalidationKind.AvailableEventsChanged)]
    public void DurableInvalidationsReadNumericAndLegacyValuesButWriteNumbers(string json, InvalidationKind expected)
    {
        var actual = JsonSerializer.Deserialize<InvalidationKind>(json);
        Assert.Equal(expected, actual);
        Assert.Equal(((int)expected).ToString(System.Globalization.CultureInfo.InvariantCulture), JsonSerializer.Serialize(actual));
    }

    [Theory]
    [InlineData("\"unknown-kind\"")]
    [InlineData("true")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("2147483648")]
    public void MalformedInvalidationsFailInsteadOfBecomingADefaultKind(string json) =>
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<InvalidationKind>(json));
}
