using Platform.Live.Domain.Rides;

namespace Platform.Live.Application.Rides;

public interface IRideReportStore
{
    Task<bool> IsKnownAsync(RideReportId id, CancellationToken cancellationToken);

    void Add(RideReport report);

    Task<IReadOnlyList<RideDay>> SumDaysAsync(DateOnly from, CancellationToken cancellationToken);

    Task<IReadOnlyList<KindSpeeds>> SumSpeedsAsync(DateOnly from, CancellationToken cancellationToken);
}

public sealed record KindSpeeds(Vehicle? Vehicle, string? Phone, int Rides, SpeedSums Warned, SpeedSums Late, SpeedSums Silent);

public sealed record RideDay(
    DateOnly Day,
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
    long BatteryUsed,
    long BatteryMinutes);
