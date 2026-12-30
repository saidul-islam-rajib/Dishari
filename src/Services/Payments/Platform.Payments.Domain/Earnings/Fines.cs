using Platform.Domain;
using Platform.Payments.Domain.Book;

namespace Platform.Payments.Domain.Earnings;

public readonly record struct PayerFineId(Guid Value) : IEntityId<PayerFineId>
{
    public static PayerFineId From(Guid value) => new(value);
}

public readonly record struct EarnerFineId(Guid Value) : IEntityId<EarnerFineId>
{
    public static EarnerFineId From(Guid value) => new(value);
}

public enum EarnerFineState
{
    Open,
    Taken,
    Removed,
    PaidBack,
}

public sealed class PayerFine : AggregateRoot<PayerFineId>
{
    public PayerFine(PayerFineId id, FinishedOrderId orderId, long paisa, Guid? goesTo, long sharePaisa)
        : base(id)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(paisa);
        ArgumentOutOfRangeException.ThrowIfNegative(sharePaisa);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(sharePaisa, paisa);
        (OrderId, Paisa, GoesTo, SharePaisa) = (orderId, paisa, goesTo, goesTo is null ? 0 : sharePaisa);
    }

    private PayerFine()
    {
    }

    public FinishedOrderId OrderId { get; private set; }

    public long Paisa { get; private set; }

    public Guid? GoesTo { get; private set; }

    public long SharePaisa { get; private set; }

    public DateTimeOffset? TakenAt { get; private set; }

    public Guid? PayoutId { get; private set; }

    public void Take(DateTimeOffset now) => TakenAt ??= now;

    public void PayWith(Guid? payout) => PayoutId = payout;

    public IReadOnlyList<Movement> MakeMovements(FinishedOrder order)
    {
        ArgumentNullException.ThrowIfNull(order);
        var fines = new Pot(Purpose.Fines);
        var from = order.IsCash ? new Pot(Purpose.OwedByPerson, order.EarnerId) : new Pot(Purpose.Orders);
        return GoesTo is { } person
            ? [new(fines, from, Paisa), new(new Pot(Purpose.OwedToPerson, person), fines, SharePaisa)]
            : [new(fines, from, Paisa)];
    }
}

public sealed class EarnerFine : AggregateRoot<EarnerFineId>
{
    public EarnerFine(EarnerFineId id, Guid earnerId, long paisa, DateTimeOffset givenAt)
        : base(id)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(paisa);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(paisa, Booking.Most);
        (EarnerId, Paisa, GivenAt) = (earnerId, paisa, givenAt);
    }

    private EarnerFine()
    {
    }

    public Guid EarnerId { get; private set; }

    public long Paisa { get; private set; }

    public DateTimeOffset GivenAt { get; private set; }

    public EarnerFineState State { get; private set; }

    public DateTimeOffset? EndedAt { get; private set; }

    public Movement Take(DateTimeOffset now)
    {
        if (State != EarnerFineState.Open)
        {
            throw new InvalidOperationException("Only an open fine can be taken.");
        }

        (State, EndedAt) = (EarnerFineState.Taken, now);
        return new Movement(new Pot(Purpose.Fines), new Pot(Purpose.OwedToPerson, EarnerId), Paisa);
    }

    public Movement? Remove(DateTimeOffset now)
    {
        switch (State)
        {
            case EarnerFineState.Open:
                (State, EndedAt) = (EarnerFineState.Removed, now);
                return null;
            case EarnerFineState.Taken:
                (State, EndedAt) = (EarnerFineState.PaidBack, now);
                return new Movement(new Pot(Purpose.OwedToPerson, EarnerId), new Pot(Purpose.Fines), Paisa);
            default:
                return null;
        }
    }
}
