using Platform.Domain;

namespace Platform.Rides.Domain.Fines;

public readonly record struct FineCreditId(Guid Value) : IEntityId<FineCreditId>
{
    public static FineCreditId From(Guid value) => new(value);
}

public enum CreditState
{
    Waiting,
    Open,
    OnTrip,
    Used,
}

public enum CreditReason
{
    RiderCancelled,
    WrongFine,
}

public sealed class FineCredit : AggregateRoot<FineCreditId>
{
    public FineCredit(
        FineCreditId id, Guid accountId, Guid fineId, CreditReason reason, long paisa, bool waits, DateTimeOffset givenAt)
        : base(id)
    {
        (AccountId, FineId, Reason, Paisa, GivenAt) = (accountId, fineId, reason, paisa, givenAt);
        (State, IsAdvance) = (waits ? CreditState.Waiting : CreditState.Open, !waits && reason == CreditReason.RiderCancelled);
    }

    private FineCredit()
    {
    }

    public Guid AccountId { get; private set; }

    public Guid FineId { get; private set; }

    public CreditReason Reason { get; private set; }

    public long Paisa { get; private set; }

    public bool IsAdvance { get; private set; }

    public DateTimeOffset GivenAt { get; private set; }

    public CreditState State { get; private set; }

    public Guid? CarriedBy { get; private set; }

    public int Version { get; private set; } = 1;

    public void Free()
    {
        if (State == CreditState.Waiting)
        {
            Move(CreditState.Open, null);
        }
    }

    public void PutOn(Guid trip) => Move(CreditState.OnTrip, trip);

    public void Release() => Move(CreditState.Open, null);

    public void Use() => Move(CreditState.Used, CarriedBy);

    private void Move(CreditState state, Guid? trip)
    {
        (State, CarriedBy) = (state, trip);
        Version++;
    }
}
