using Platform.Dangers;

namespace Platform.Tracking.Domain.Meetings;

public enum ApproachStep
{
    Coming,
    Standing,
    WrongWay,
    AtPickup,
}

public sealed record ApproachRule(int ArriveMetres, int StillMetres, TimeSpan StandingAfter, int WrongWayMetres);

public sealed record RoadPlan(Guid Number, Place Pickup, Place Target, bool LeadsToCustomer, IReadOnlyList<Place> Line, int? Metres, int? Seconds)
{
    public IReadOnlyList<Place> Stops { get; init; } = [];

    public bool IsAbout() => Metres is null;

    public bool IsLeft(Place place, int offRoadMetres) => IsAbout() || Line.MetresFrom(place) > offRoadMetres;

    public double MetresLeft(Place place)
    {
        ArgumentNullException.ThrowIfNull(place);
        return Metres is { } metres ? (metres * (1 - Line.ShareAt(place))) + Line.MetresFrom(place) : place.MetresTo(Target);
    }

    public TimeSpan? TimeLeft(Place place) => Seconds is { } seconds ? TimeSpan.FromSeconds(seconds * (1 - Line.ShareAt(place))) : null;
}

public sealed record Approach(
    Place Target, double Metres, double LeastMetres, TimeSpan? TimeLeft, bool IsAbout, LivePoint StillFrom, ApproachStep Step, DateTimeOffset Since, DateTimeOffset At)
{
    private const int LeavingFactor = 2;
    private static readonly TimeSpan _next = TimeSpan.FromMilliseconds(1);

    public static Approach Follow(Approach? before, RoadPlan plan, LivePoint rider, Place? customer, ApproachRule rule)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(rider);
        ArgumentNullException.ThrowIfNull(rule);
        var metres = plan.MetresLeft(rider.Place);
        var least = before?.Target == plan.Target ? Math.Min(before.LeastMetres, metres) : metres;
        var stillFrom = before is not null && before.StillFrom.Place.MetresTo(rider.Place) <= rule.StillMetres ? before.StillFrom : rider;
        var step = StepOf();
        var since = step == before?.Step ? before.Since : step == ApproachStep.Standing ? stillFrom.At : rider.At;

        if (before is not null && step != before.Step && since <= before.Since)
        {
            since = before.Since + _next;
        }

        return new Approach(plan.Target, metres, least, plan.TimeLeft(rider.Place), plan.IsAbout(), stillFrom, step, since, rider.At);

        ApproachStep StepOf()
        {
            var reach = rule.ArriveMetres * (before?.Step == ApproachStep.AtPickup ? LeavingFactor : 1);

            if (rider.Place.MetresTo(plan.Pickup) <= reach || (plan.LeadsToCustomer && customer is not null && rider.Place.MetresTo(customer) <= reach))
            {
                return ApproachStep.AtPickup;
            }

            if (rider.At - stillFrom.At >= rule.StandingAfter)
            {
                return ApproachStep.Standing;
            }

            return metres > least + rule.WrongWayMetres ? ApproachStep.WrongWay : ApproachStep.Coming;
        }
    }
}
