using Platform.Application;

namespace Platform.Live.Application.Rides;

internal static class RidePeriod
{
    private const int DaysInWeek = 7;

    public static DateOnly StartOf(SettingValues values, TimeProvider clock) =>
        StartOfWeek(DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime)).AddDays(-DaysInWeek * (values.WholeNumber(LiveSettings.RideWeeks) - 1));

    public static DateOnly StartOfWeek(DateOnly day) => day.AddDays(-(int)day.DayOfWeek);
}
