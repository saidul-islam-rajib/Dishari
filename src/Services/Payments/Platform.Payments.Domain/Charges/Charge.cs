using Platform.Domain;

namespace Platform.Payments.Domain.Charges;

public readonly record struct ChargeId(Guid Value) : IEntityId<ChargeId>
{
    public static ChargeId From(Guid value) => new(value);
}

public enum ChargeState
{
    Open,
    Paid,
    Expired,
    Withdrawn,
}

public static class ChargeErrorCodes
{
    public const string Unknown = "charges.unknown";
    public const string Closed = "charges.closed";
    public const string Waiting = "charges.waiting";
    public const string WayOff = "charges.way_off";
    public const string CompanySilent = "charges.company_silent";
    public const string TooManyTries = "charges.too_many_tries";
}

public sealed record ChargePaid(ChargeId Id, string Kind, Guid OrderId, Guid PayerId, DateTimeOffset OccurredAt)
    : DomainEvent(Id.Value, OccurredAt);

public sealed class Charge : AggregateRoot<ChargeId>
{
    public Charge(ChargeId id, string kind, Guid orderId, Guid payerId, long paisa, DateTimeOffset lastMoment, DateTimeOffset now)
        : base(id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(kind);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(paisa);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(paisa, Book.Booking.Most);
        (Kind, OrderId, PayerId, Paisa, LastMoment, MadeAt) = (kind, orderId, payerId, paisa, lastMoment, now);
    }

    private Charge()
    {
    }

    public string Kind { get; private set; } = string.Empty;

    public Guid OrderId { get; private set; }

    public Guid PayerId { get; private set; }

    public long Paisa { get; private set; }

    public ChargeState State { get; private set; }

    public string? Way { get; private set; }

    public Guid? PaidBy { get; private set; }

    public DateTimeOffset MadeAt { get; private set; }

    public DateTimeOffset LastMoment { get; private set; }

    public DateTimeOffset? EndedAt { get; private set; }

    public bool CanBePaid(DateTimeOffset now) => State == ChargeState.Open && now < LastMoment;

    public bool Settle(ChargeTry paid, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(paid);

        if (State != ChargeState.Open || paid.Received != Paisa)
        {
            return false;
        }

        (State, Way, PaidBy, EndedAt) = (ChargeState.Paid, paid.Way, paid.Id.Value, now);
        Raise(new ChargePaid(Id, Kind, OrderId, PayerId, now));
        return true;
    }

    public bool Expire(DateTimeOffset now)
    {
        if (State != ChargeState.Open || now < LastMoment)
        {
            return false;
        }

        (State, EndedAt) = (ChargeState.Expired, now);
        return true;
    }

    public bool Withdraw(DateTimeOffset now)
    {
        if (State is ChargeState.Withdrawn or ChargeState.Expired)
        {
            return false;
        }

        (State, EndedAt) = (ChargeState.Withdrawn, now);
        return true;
    }
}
