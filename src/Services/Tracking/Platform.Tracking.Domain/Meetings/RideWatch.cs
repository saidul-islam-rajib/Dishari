using Platform.Dangers;

namespace Platform.Tracking.Domain.Meetings;

public enum RideDoubt
{
    LongStop,
    OtherRoad,
}

public sealed record WatchRule(
    int StillMetres, TimeSpan StopAfter, int StopReachMetres, int OffRoadMetres, TimeSpan OffRoadAfter, TimeSpan GapAfter, TimeSpan AgainAfter);

public sealed record RideWatch(
    LivePoint Newest, LivePoint StillFrom, LivePoint? OffRoadFrom, RideDoubt? Doubt, RideDoubt? ToldDoubt, DateTimeOffset? ToldAt)
{
    public static RideWatch Follow(RideWatch? before, RoadPlan plan, LivePoint point, WatchRule rule)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(point);
        ArgumentNullException.ThrowIfNull(rule);
        var known = before is not null && point.At - before.Newest.At <= rule.GapAfter ? before : null;
        var stillFrom = known is not null && known.StillFrom.Place.MetresTo(point.Place) <= rule.StillMetres ? known.StillFrom : point;
        var offRoadFrom = !plan.IsAbout() && plan.Line.MetresFrom(point.Place) > rule.OffRoadMetres ? known?.OffRoadFrom ?? point : null;
        return new RideWatch(point, stillFrom, offRoadFrom, DoubtOf(), before?.ToldDoubt, before?.ToldAt);

        RideDoubt? DoubtOf()
        {
            if (offRoadFrom is not null
                && point.At - offRoadFrom.At >= rule.OffRoadAfter
                && point.Place.MetresTo(plan.Target) >= offRoadFrom.Place.MetresTo(plan.Target))
            {
                return RideDoubt.OtherRoad;
            }

            return point.At - stillFrom.At >= rule.StopAfter && !plan.Stops.Append(plan.Target).Any(stop => stop.MetresTo(point.Place) <= rule.StopReachMetres)
                ? RideDoubt.LongStop
                : null;
        }
    }

    public bool ShouldTell(WatchRule rule)
    {
        ArgumentNullException.ThrowIfNull(rule);
        return Doubt is not null && (Doubt != ToldDoubt || ToldAt is not { } told || Newest.At - told >= rule.AgainAfter);
    }

    public RideWatch Told() => this with { ToldDoubt = Doubt, ToldAt = Newest.At };
}
