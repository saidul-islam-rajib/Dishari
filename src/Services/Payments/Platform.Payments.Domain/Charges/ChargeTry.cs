using Platform.Domain;

namespace Platform.Payments.Domain.Charges;

public readonly record struct ChargeTryId(Guid Value) : IEntityId<ChargeTryId>
{
    public static ChargeTryId From(Guid value) => new(value);
}

public enum TryState
{
    Started,
    Waiting,
    Paid,
    Refused,
    Left,
}

public sealed class ChargeTry : AggregateRoot<ChargeTryId>
{
    public ChargeTry(ChargeTryId id, ChargeId chargeId, string way, bool keepsCard, DateTimeOffset now, DateTimeOffset? nextAt)
        : base(id) => (ChargeId, Way, KeepsCard, MadeAt, NextAt) = (chargeId, way, keepsCard, now, nextAt);

    public ChargeTry(ChargeTryId id, ChargeId chargeId, string way, string? reference, DateTimeOffset now, DateTimeOffset? until)
        : base(id) =>
        (ChargeId, Way, Reference, MadeAt, NextAt, ByHand, State) = (chargeId, way, reference, now, until, true, TryState.Waiting);

    private ChargeTry()
    {
    }

    public ChargeId ChargeId { get; private set; }

    public string Way { get; private set; } = string.Empty;

    public bool KeepsCard { get; private set; }

    public bool ByHand { get; private set; }

    public string? Reference { get; private set; }

    public TryState State { get; private set; }

    public string? CompanyNumber { get; private set; }

    public long Received { get; private set; }

    public int Asked { get; private set; }

    public DateTimeOffset MadeAt { get; private set; }

    public DateTimeOffset? AskedAt { get; private set; }

    public DateTimeOffset? NextAt { get; private set; }

    public DateTimeOffset? EndedAt { get; private set; }

    public bool IsPaid => State == TryState.Paid;

    public void Wait(bool hasPaid, DateTimeOffset now, DateTimeOffset nextAt)
    {
        if (IsPaid)
        {
            return;
        }

        State = hasPaid ? TryState.Waiting : State;
        (AskedAt, NextAt) = (now, nextAt);
        Asked++;
    }

    public void AskAgain(DateTimeOffset at)
    {
        if (!IsPaid)
        {
            NextAt = at;
        }
    }

    public void End(bool isLeft, DateTimeOffset now)
    {
        if (!IsPaid)
        {
            (State, AskedAt, NextAt, EndedAt) = (isLeft ? TryState.Left : TryState.Refused, now, null, now);
        }
    }

    public bool Arrive(long paisa, string companyNumber, DateTimeOffset now)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(paisa);
        ArgumentException.ThrowIfNullOrWhiteSpace(companyNumber);

        if (IsPaid)
        {
            return false;
        }

        (State, Received, CompanyNumber) = (TryState.Paid, paisa, companyNumber);
        (AskedAt, NextAt, EndedAt) = (now, null, now);
        return true;
    }
}
