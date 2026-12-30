using Platform.Dangers;

namespace Platform.Tracking.Domain.Meetings;

public sealed record LivePoint(Place Place, double AccuracyMetres, bool IsStanding, DateTimeOffset At);

public sealed record JumpRule(int HighestKmh, int WorstAccuracyMetres)
{
    private const double SecondsPerHour = 3600;
    private const double MetresPerKm = 1000;

    public bool CanReach(LivePoint from, LivePoint to)
    {
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(to);
        var driven = (to.At - from.At).TotalSeconds * HighestKmh * MetresPerKm / SecondsPerHour;
        return from.Place.MetresTo(to.Place) <= driven + Doubt(from) + Doubt(to);
    }

    private double Doubt(LivePoint point) => Math.Min(point.AccuracyMetres, WorstAccuracyMetres);
}

public sealed record LiveTrack(LivePoint Newest, LivePoint? Doubted)
{
    public static LiveTrack Add(LiveTrack? track, LivePoint point, JumpRule rule)
    {
        ArgumentNullException.ThrowIfNull(point);
        ArgumentNullException.ThrowIfNull(rule);

        if (track is null)
        {
            return new LiveTrack(point, null);
        }

        if (point.At <= track.Newest.At || point.At <= track.Doubted?.At)
        {
            return track;
        }

        return rule.CanReach(track.Newest, point) || (track.Doubted is { } doubted && rule.CanReach(doubted, point))
            ? new LiveTrack(point, null)
            : track with { Doubted = point };
    }
}
