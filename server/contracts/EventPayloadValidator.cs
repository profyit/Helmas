using System.Globalization;
using FluentValidation;

namespace FieldEventManagement.Contracts;

public sealed class EventPayloadValidator : AbstractValidator<EventPayload>
{
    public EventPayloadValidator()
    {
        RuleFor(value => value.SchemaVersion).Equal(CanonicalPayload.SchemaVersion);
        RuleFor(value => value.SourceId).NotEmpty().MaximumLength(IngestionLimits.SourceId)
            .Must(ValidIdentifier);
        RuleFor(value => value.ExternalEventId).NotEmpty().MaximumLength(IngestionLimits.ExternalEventId)
            .Must(ValidIdentifier);
        RuleFor(value => value.Type).NotEmpty().MaximumLength(IngestionLimits.Type);
        RuleFor(value => value.Title).NotEmpty().MaximumLength(IngestionLimits.Title);
        RuleFor(value => value.Description).MaximumLength(IngestionLimits.Description);
        RuleFor(value => value.LocationLabel).MaximumLength(IngestionLimits.LocationLabel);
        RuleFor(value => value.Priority).IsInEnum();
        ConfigureCoordinates();
        RuleFor(value => value.OccurredAtUtc).Must(value => TryTimestamp(value, out _))
            .WithMessage("A timestamp with explicit UTC/offset and at most millisecond precision is required.");
    }

    private void ConfigureCoordinates()
    {
        RuleFor(value => value.Latitude).InclusiveBetween(-90m, 90m).Must(ValidCoordinate);
        RuleFor(value => value.Longitude).InclusiveBetween(-180m, 180m).Must(ValidCoordinate);
        RuleFor(value => value.Longitude).Must((value, _) => value.Latitude.HasValue == value.Longitude.HasValue)
            .WithMessage("Coordinates must be supplied together.");
    }

    private static bool ValidIdentifier(string? value) => value is not null && value == value.Trim();
    private static bool ValidCoordinate(decimal? value) => value is null
        || decimal.Round(value.Value, CanonicalPayload.CoordinateDecimals) == value.Value;

    public static bool TryTimestamp(string? value, out DateTimeOffset timestamp)
    {
        string[] formats = ["yyyy-MM-dd'T'HH:mm:ssK", "yyyy-MM-dd'T'HH:mm:ss.fK", "yyyy-MM-dd'T'HH:mm:ss.ffK", "yyyy-MM-dd'T'HH:mm:ss.fffK"];
        timestamp = default;
        return value is not null && (value.EndsWith('Z') || HasOffset(value))
            && DateTimeOffset.TryParseExact(value, formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out timestamp);
    }

    private static bool HasOffset(string value) => value.Length >= 6 && value[^3] == ':' && value[^6] is '+' or '-';
}
