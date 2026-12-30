using Platform.Domain;
using Platform.Rides.Domain.Cancelling;
using Platform.Rides.Domain.Trips;

namespace Platform.Rides.Domain.Fines;

public readonly record struct CancelRecordId(Guid Value) : IEntityId<CancelRecordId>
{
    public static CancelRecordId From(Guid value) => new(value);
}

public sealed record CancelDecision(bool IsOtherAtFault, DateTimeOffset At);

public sealed class CancelRecord : AggregateRoot<CancelRecordId>
{
    public CancelRecord(TripCancel cancel, Trip trip, long finePaisa, bool isSamePair)
        : base(new CancelRecordId(Known(cancel).Number))
    {
        ArgumentNullException.ThrowIfNull(trip);
        (TripId, CustomerId, RiderId, By) = (trip.Id.Value, trip.CustomerId, cancel.RiderId, cancel.By);
        (Reason, Cause, HadTravelled, FinePaisa, At) = (cancel.Reason, cancel.Verdict.Cause, cancel.HadTravelled, finePaisa, cancel.At);
        (IsSamePair, NeedsLook) = (isSamePair, isSamePair || cancel.Verdict.NeedsLook);
        CountsFor = cancel.CountsFor() is { } person ? AccountOf(person) : null;
    }

    private CancelRecord()
    {
    }

    public Guid TripId { get; private set; }

    public Guid CustomerId { get; private set; }

    public Guid RiderId { get; private set; }

    public TripPerson By { get; private set; }

    public CancelReason Reason { get; private set; }

    public FineCause Cause { get; private set; }

    public bool HadTravelled { get; private set; }

    public long FinePaisa { get; private set; }

    public DateTimeOffset At { get; private set; }

    public Guid? CountsFor { get; private set; }

    public bool IsSamePair { get; private set; }

    public bool NeedsLook { get; private set; }

    public CancelDecision? Decision { get; private set; }

    public int Version { get; private set; } = 1;

    public TripPerson Other() => By == TripPerson.Customer ? TripPerson.Rider : TripPerson.Customer;

    public bool WasClaim() => Cause is FineCause.Safety or FineCause.Claim;

    public Guid AccountOf(TripPerson person) => person == TripPerson.Customer ? CustomerId : RiderId;

    public void Decide(bool isOtherAtFault, DateTimeOffset now)
    {
        (Decision, NeedsLook) = (new CancelDecision(isOtherAtFault, now), false);
        CountsFor ??= isOtherAtFault ? AccountOf(Other()) : null;
        Version++;
    }

    private static TripCancel Known(TripCancel cancel)
    {
        ArgumentNullException.ThrowIfNull(cancel);
        return cancel;
    }
}

public readonly record struct PauseId(Guid Value) : IEntityId<PauseId>
{
    public static PauseId From(Guid value) => new(value);
}

public sealed class Pause : AggregateRoot<PauseId>
{
    public Pause(PauseId id, DateTimeOffset now, DateTimeOffset until)
        : base(id) => (GivenAt, Until) = (now, until);

    private Pause()
    {
    }

    public DateTimeOffset GivenAt { get; private set; }

    public DateTimeOffset Until { get; private set; }

    public int Times { get; private set; } = 1;

    public int Version { get; private set; } = 1;

    public bool HoldsAt(DateTimeOffset now) => now < Until;

    public void Again(DateTimeOffset now, DateTimeOffset until)
    {
        (GivenAt, Until) = (now, until);
        Times++;
        Version++;
    }

    public void Lift(DateTimeOffset now)
    {
        Until = now;
        Version++;
    }
}
