using Platform.Domain;
using Platform.Payments.Domain.Book;

namespace Platform.Payments.Domain.Refunds;

public readonly record struct RefundId(Guid Value) : IEntityId<RefundId>
{
    public static RefundId From(Guid value) => new(value);
}

public enum RefundCause
{
    PaidTwice,
    PaidLate,
    WrongAmount,
    Withdrawn,
    PaidTooMuch,
    NotReal,
}

public enum RefundState
{
    Sending,
    Sent,
    Refused,
}

public sealed class Refund : AggregateRoot<RefundId>
{
    public Refund(RefundId id, Guid chargeId, Guid tryId, Guid personId, long paisa, RefundCause cause, Purpose from, bool byHand, DateTimeOffset now)
        : base(id)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(paisa);
        (ChargeId, TryId, PersonId, Paisa, Cause, From, ByHand, MadeAt) =
            (chargeId, tryId, personId, paisa, cause, from, byHand, now);
    }

    private Refund()
    {
    }

    public Guid ChargeId { get; private set; }

    public Guid TryId { get; private set; }

    public Guid PersonId { get; private set; }

    public long Paisa { get; private set; }

    public RefundCause Cause { get; private set; }

    public Purpose From { get; private set; }

    public bool ByHand { get; private set; }

    public RefundState State { get; private set; }

    public DateTimeOffset MadeAt { get; private set; }

    public DateTimeOffset? EndedAt { get; private set; }

    public bool End(bool isSent, DateTimeOffset now)
    {
        if (State != RefundState.Sending)
        {
            return false;
        }

        (State, EndedAt) = (isSent ? RefundState.Sent : RefundState.Refused, now);
        return true;
    }
}
