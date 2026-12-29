namespace Platform.Domain;

public static class ClockExtensions
{
    public static DateOnly GetDate(this TimeProvider clock, TimeZoneInfo zone)
    {
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(zone);
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), zone).DateTime);
    }

    public static DateTimeOffset GetStartOfDay(this TimeProvider clock, TimeZoneInfo zone) =>
        clock.GetDate(zone).GetStart(zone);

    public static DateTimeOffset GetStart(this DateOnly date, TimeZoneInfo zone)
    {
        ArgumentNullException.ThrowIfNull(zone);
        var midnight = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);

        while (zone.IsInvalidTime(midnight))
        {
            midnight = midnight.AddMinutes(1);
        }

        var offset = zone.IsAmbiguousTime(midnight)
            ? zone.GetAmbiguousTimeOffsets(midnight).Max()
            : zone.GetUtcOffset(midnight);

        return new DateTimeOffset(midnight, offset);
    }
}
