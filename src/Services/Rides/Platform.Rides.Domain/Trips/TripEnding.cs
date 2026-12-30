using Platform.Dangers;

namespace Platform.Rides.Domain.Trips;

public enum EndReason
{
    Arrived,
    CustomerWish,
    Breakdown,
    Accident,
    Sickness,
    RoadClosed,
    Unsafe,
}

public sealed record TripEnding(
    EndReason Reason, TripPerson By, Place Place, int Metres, long TotalPaisa, long FeePaisa, bool NeedsLook)
{
    private static readonly EndReason[] _safety = [EndReason.Accident, EndReason.Unsafe];

    public static bool IsSafety(EndReason reason) => _safety.Contains(reason);
}

public sealed record WaitingRule(int FreeMinutes, int LongestMinutes, long MinutePaisa)
{
    public long CostOf(TimeSpan waited) =>
        Math.Clamp((int)waited.TotalMinutes - FreeMinutes, 0, LongestMinutes) * MinutePaisa;
}

public sealed record AgainRule(int AfterMinutes, int MostRiders);

public sealed record AcceptRule(TimeSpan LateAfter, TimeSpan FreeFor);
