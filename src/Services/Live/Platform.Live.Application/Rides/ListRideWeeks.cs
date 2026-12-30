using Platform.Application;
using Platform.Domain;
using Platform.Live.Application.Access;

namespace Platform.Live.Application.Rides;

public sealed record RideWeek(
    DateOnly From,
    int Rides,
    int FailedRides,
    long Minutes,
    long PausedSeconds,
    long NoMapSeconds,
    long Warnings,
    long Repeats,
    long Late,
    long Beeps,
    long Failures,
    double? BatteryPercentAnHour)
{
    private const double MinutesInHour = 60;

    public static RideWeek Sum(DateOnly from, IReadOnlyCollection<RideDay> days)
    {
        ArgumentNullException.ThrowIfNull(days);
        var batteryMinutes = days.Sum(day => day.BatteryMinutes);
        return new RideWeek(
            from,
            days.Sum(day => day.Rides),
            days.Sum(day => day.FailedRides),
            days.Sum(day => day.Minutes),
            days.Sum(day => day.PausedSeconds),
            days.Sum(day => day.NoMapSeconds),
            days.Sum(day => day.Warnings),
            days.Sum(day => day.Repeats),
            days.Sum(day => day.Late),
            days.Sum(day => day.Beeps),
            days.Sum(day => day.Failures),
            batteryMinutes == 0 ? null : days.Sum(day => day.BatteryUsed) * MinutesInHour / batteryMinutes);
    }
}

public sealed record ListRideWeeks : IQuery<IReadOnlyList<RideWeek>>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ViewDangers);
}

public sealed class ListRideWeeksHandler(IRideReportStore reports, ISettings settings, TimeProvider clock)
    : IRequestHandler<ListRideWeeks, IReadOnlyList<RideWeek>>
{
    public async Task<Result<IReadOnlyList<RideWeek>>> HandleAsync(ListRideWeeks request, CancellationToken cancellationToken)
    {
        var from = RidePeriod.StartOf(await settings.ReadAsync(cancellationToken), clock);
        var days = await reports.SumDaysAsync(from, cancellationToken);

        return Result.Success<IReadOnlyList<RideWeek>>(
            [.. days.GroupBy(day => RidePeriod.StartOfWeek(day.Day)).OrderByDescending(week => week.Key).Select(week => RideWeek.Sum(week.Key, [.. week]))]);
    }
}
