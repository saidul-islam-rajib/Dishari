using Platform.Rides.Domain.Trips;

namespace Platform.Rides.Domain.Cancelling;

public enum CancelReason
{
    ChangedMind,
    WrongPlace,
    TakesTooLong,
    RiderNotComing,
    AskedToCancel,
    OtherVehicleOrPerson,
    Unsafe,
    Accident,
    Emergency,
    Breakdown,
    RoadClosed,
    CustomerMissing,
}

public enum FineCause
{
    None,
    FreeTime,
    Safety,
    Claim,
    Late,
    TooManyRiders,
    OtherPerson,
    OwnChoice,
}

public enum ApproachState
{
    Coming,
    Standing,
    WrongWay,
    AtPickup,
}

public sealed record Approach(ApproachState State, DateTimeOffset Since);

public sealed record CancelRule(int StandingMinutes, int LateMinutes, int MissingMinutes, int MostRiders, long CustomerFinePaisa, long RiderFinePaisa)
{
    public long FineFor(TripPerson? person) => person switch
    {
        TripPerson.Customer => CustomerFinePaisa,
        TripPerson.Rider => RiderFinePaisa,
        _ => 0,
    };
}

public sealed record Verdict(FineCause Cause, TripPerson? Fined, bool NeedsLook = false);

public static class CancelJudge
{
    private static readonly CancelReason[] _safety = [CancelReason.Unsafe, CancelReason.Accident, CancelReason.Emergency];
    private static readonly CancelReason[] _claims =
        [CancelReason.AskedToCancel, CancelReason.OtherVehicleOrPerson, CancelReason.Breakdown, CancelReason.RoadClosed];

    private static readonly CancelReason[] _onlyCustomer =
        [CancelReason.RiderNotComing, CancelReason.OtherVehicleOrPerson, CancelReason.TakesTooLong];

    private static readonly CancelReason[] _onlyRider = [CancelReason.Breakdown, CancelReason.RoadClosed, CancelReason.CustomerMissing];

    public static bool Suits(this CancelReason reason, TripPerson person) =>
        !(person == TripPerson.Rider ? _onlyCustomer : _onlyRider).Contains(reason);

    public static bool IsMissing(Trip trip, CancelRule rule, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(trip);
        ArgumentNullException.ThrowIfNull(rule);
        return trip.State == TripState.Arrived
            && now >= trip.ArrivedAt!.Value.AddMinutes(rule.MissingMinutes)
            && trip.Approach?.State == ApproachState.AtPickup;
    }

    public static Verdict Judge(Trip trip, TripPerson person, CancelReason reason, CancelRule rule, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(trip);
        ArgumentNullException.ThrowIfNull(rule);

        if (_safety.Contains(reason))
        {
            return new Verdict(FineCause.Safety, null, true);
        }

        if (reason == CancelReason.CustomerMissing)
        {
            return new Verdict(FineCause.OtherPerson, TripPerson.Customer);
        }

        if (now <= trip.FreeUntil)
        {
            return new Verdict(FineCause.FreeTime, null);
        }

        return person == TripPerson.Rider ? JudgeRider(reason) : JudgeCustomer(trip, reason, rule, now);
    }

    private static Verdict JudgeRider(CancelReason reason) => _claims.Contains(reason)
        ? new Verdict(FineCause.Claim, null, true)
        : new Verdict(FineCause.OwnChoice, TripPerson.Rider);

    private static Verdict JudgeCustomer(Trip trip, CancelReason reason, CancelRule rule, DateTimeOffset now)
    {
        if (IsRiderAtFault(trip, rule, now))
        {
            return new Verdict(FineCause.OtherPerson, TripPerson.Rider);
        }

        if (now > trip.ExpectedAt?.AddMinutes(rule.LateMinutes) && trip.State == TripState.Accepted)
        {
            return new Verdict(FineCause.Late, null);
        }

        if (trip.Riders >= rule.MostRiders)
        {
            return new Verdict(FineCause.TooManyRiders, null);
        }

        return _claims.Contains(reason) || (reason == CancelReason.RiderNotComing && trip.Approach is null)
            ? new Verdict(FineCause.Claim, null, true)
            : new Verdict(FineCause.OwnChoice, TripPerson.Customer);
    }

    private static bool IsRiderAtFault(Trip trip, CancelRule rule, DateTimeOffset now) => trip.Approach is { } approach
        && approach.State is not (ApproachState.Coming or ApproachState.AtPickup)
        && now >= Later(approach.Since, trip.ArrivedAt ?? trip.AcceptedAt!.Value).AddMinutes(rule.StandingMinutes);

    private static DateTimeOffset Later(DateTimeOffset one, DateTimeOffset other) => one > other ? one : other;
}

public sealed record CancelAnswer(
    Guid Number, TripPerson Person, CancelReason Reason, Verdict Verdict, long FinePaisa, DateTimeOffset GoodUntil);

public sealed record TripCancel(
    Guid Number, TripPerson By, Guid RiderId, CancelReason Reason, Verdict Verdict, long FinePaisa, bool HadTravelled, DateTimeOffset At)
{
    public TripPerson? CountsFor() => Verdict.Fined ?? (Verdict.Cause is FineCause.FreeTime or FineCause.OwnChoice ? By : null);
}

public static class CancelErrorCodes
{
    public const string AskAgain = "cancelling.ask_again";
    public const string WrongReason = "cancelling.wrong_reason";
    public const string NotMissing = "cancelling.not_missing";
}
