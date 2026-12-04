using System.Globalization;
using FieldEventManagement.Backend.Domain.Events;

namespace FieldEventManagement.Backend.Tests;

[Trait("TestType", "Unit")]
public sealed class EventCoordinateValidationTests
{
    [Theory]
    [InlineData(null, null, true)]
    [InlineData("90", "180", true)]
    [InlineData("-90", "-180", true)]
    [InlineData("32.123456", "-34.123456", true)]
    [InlineData("0", "0", true)]
    [InlineData(null, "0", false)]
    [InlineData("0", null, false)]
    [InlineData("90.000001", "0", false)]
    [InlineData("-90.000001", "0", false)]
    [InlineData("0", "180.000001", false)]
    [InlineData("0", "-180.000001", false)]
    [InlineData("32.1234567", "0", false)]
    [InlineData("0", "-34.1234567", false)]
    public void CoordinatesPreserveExactBoundsPairingAndSixDigitPrecision(string? latitude, string? longitude, bool valid)
    {
        var lat = latitude is null ? (decimal?)null : decimal.Parse(latitude, CultureInfo.InvariantCulture);
        var lon = longitude is null ? (decimal?)null : decimal.Parse(longitude, CultureInfo.InvariantCulture);
        var details = new EventDetails("alarm", "Coordinate boundary", null, null, lat, lon, EventPriority.Normal,
            new DateTimeOffset(2026, 12, 4, 10, 0, 0, TimeSpan.Zero));
        var origin = new EventOrigin(Guid.CreateVersion7(), "source", "external", new string('a', 64), "machine");
        if (valid)
        {
            var value = FieldEvent.Create(origin, details, TimeProvider.System);
            Assert.Equal(lat, value.Latitude);
            Assert.Equal(lon, value.Longitude);
            Assert.Single(value.History);
            Assert.Equal(EventStatus.New, value.Status);
        }
        else
        {
            var error = Assert.Throws<ArgumentException>(() => FieldEvent.Create(origin, details, TimeProvider.System));
            Assert.Equal("details", error.ParamName);
            Assert.Contains("Coordinates must be a valid pair", error.Message, StringComparison.Ordinal);
        }
    }
}
