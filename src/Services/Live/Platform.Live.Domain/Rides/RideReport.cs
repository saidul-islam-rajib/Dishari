using Platform.Domain;

namespace Platform.Live.Domain.Rides;

public readonly record struct RideReportId(Guid Value) : IEntityId<RideReportId>
{
    public static RideReportId From(Guid value) => new(value);
}

public enum Vehicle
{
    Motorbike,
    Scooter,
    Bicycle,
    Cng,
    Car,
    Bus,
    Truck,
    Train,
}

public enum Seat
{
    Driver,
    Passenger,
}

public sealed record Travel(Vehicle? Vehicle, Seat? Seat, string? Phone = null);

public sealed record RideCounts
{
    private const int SecondsInMinute = 60;
    private const int Whole = 100;

    public int Minutes { get; init; }

    public int PausedSeconds { get; init; }

    public int NoMapSeconds { get; init; }

    public int Warnings { get; init; }

    public int Repeats { get; init; }

    public int Late { get; init; }

    public int Beeps { get; init; }

    public int Failures { get; init; }

    public int Restarts { get; init; }

    public int? BatteryUsed { get; init; }

    public PassSpeeds Speeds { get; init; } = new();

    public bool Failed(int pausedPercent) =>
        Failures > 0 || Restarts > 0 || (long)PausedSeconds * Whole > (long)Minutes * SecondsInMinute * pausedPercent;
}

public sealed class RideReport : AggregateRoot<RideReportId>
{
    public RideReport(RideReportId id, DateOnly day, string system, string version, Travel travel, RideCounts counts, bool failed)
        : base(id)
    {
        ArgumentNullException.ThrowIfNull(travel);
        ArgumentNullException.ThrowIfNull(counts);
        Day = day;
        System = system;
        AppVersion = version;
        Vehicle = travel.Vehicle;
        Seat = travel.Seat;
        Phone = travel.Phone;
        Minutes = counts.Minutes;
        PausedSeconds = counts.PausedSeconds;
        NoMapSeconds = counts.NoMapSeconds;
        Warnings = counts.Warnings;
        Repeats = counts.Repeats;
        Late = counts.Late;
        Beeps = counts.Beeps;
        Failures = counts.Failures;
        Restarts = counts.Restarts;
        BatteryUsed = counts.BatteryUsed;
        Warned = counts.Speeds.Warned;
        WarnedLate = counts.Speeds.Late;
        Silent = counts.Speeds.Silent;
        Failed = failed;
    }

    private RideReport()
    {
    }

    public DateOnly Day { get; private set; }

    public string System { get; private set; } = string.Empty;

    public string AppVersion { get; private set; } = string.Empty;

    public Vehicle? Vehicle { get; private set; }

    public Seat? Seat { get; private set; }

    public string? Phone { get; private set; }

    public int Minutes { get; private set; }

    public int PausedSeconds { get; private set; }

    public int NoMapSeconds { get; private set; }

    public int Warnings { get; private set; }

    public int Repeats { get; private set; }

    public int Late { get; private set; }

    public int Beeps { get; private set; }

    public int Failures { get; private set; }

    public int Restarts { get; private set; }

    public int? BatteryUsed { get; private set; }

    public SpeedSums Warned { get; private set; } = SpeedSums.None;

    public SpeedSums WarnedLate { get; private set; } = SpeedSums.None;

    public SpeedSums Silent { get; private set; } = SpeedSums.None;

    public bool Failed { get; private set; }
}
