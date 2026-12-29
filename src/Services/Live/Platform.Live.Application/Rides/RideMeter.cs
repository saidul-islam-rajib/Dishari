using System.Diagnostics.Metrics;

namespace Platform.Live.Application.Rides;

public sealed class RideMeter
{
    public const string MeterName = "Platform.Live";

    private long _rides;
    private long _failed;

    public RideMeter(IMeterFactory meters)
    {
        ArgumentNullException.ThrowIfNull(meters);
        var meter = meters.Create(MeterName);
        meter.CreateObservableCounter("platform.rides_reported", () => Volatile.Read(ref _rides));
        meter.CreateObservableCounter("platform.rides_failed", () => Volatile.Read(ref _failed));
    }

    public void Count(bool failed)
    {
        Interlocked.Increment(ref _rides);

        if (failed)
        {
            Interlocked.Increment(ref _failed);
        }
    }
}
