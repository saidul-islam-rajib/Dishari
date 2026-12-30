using Platform.Dangers;

namespace Platform.Tracking.Domain.Meetings;

public sealed record WanderRule(int AwayMetres, int FarMetres, int GoodAccuracyMetres, int Times);

public sealed record Wandering(double Metres, double LeastMetres, int Times, bool IsAway)
{
    public static Wandering? Follow(Wandering? before, Place pickup, LivePoint customer, WanderRule rule)
    {
        ArgumentNullException.ThrowIfNull(pickup);
        ArgumentNullException.ThrowIfNull(customer);
        ArgumentNullException.ThrowIfNull(rule);

        if (customer.AccuracyMetres > rule.GoodAccuracyMetres)
        {
            return before;
        }

        var metres = customer.Place.MetresTo(pickup);
        var least = Math.Min(before?.LeastMetres ?? metres, metres);

        if (metres <= rule.AwayMetres)
        {
            return new Wandering(metres, least, 0, false);
        }

        var times = metres - least > rule.AwayMetres ? Math.Min((before?.Times ?? 0) + 1, rule.Times) : 0;
        return new Wandering(metres, least, times, before?.IsAway == true || times == rule.Times);
    }

    public bool IsFar(WanderRule rule)
    {
        ArgumentNullException.ThrowIfNull(rule);
        return IsAway && Metres > rule.FarMetres;
    }

    public Place ChooseTarget(RoadPlan plan, LivePoint? customer, bool wantsPickup, WanderRule rule)
    {
        ArgumentNullException.ThrowIfNull(plan);

        if (wantsPickup || !IsAway || IsFar(rule) || customer is null)
        {
            return plan.Pickup;
        }

        return customer.IsStanding && customer.Place.MetresTo(plan.Target) > rule.GoodAccuracyMetres ? customer.Place : plan.Target;
    }
}
