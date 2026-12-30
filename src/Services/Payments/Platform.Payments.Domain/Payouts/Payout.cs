using Platform.Domain;

namespace Platform.Payments.Domain.Payouts;

public readonly record struct PayoutId(Guid Value) : IEntityId<PayoutId>
{
    public static PayoutId From(Guid value) => new(value);
}

public enum PayoutOccasion
{
    Daily,
    Asked,
    Leaving,
}

public enum PayoutState
{
    Approval,
    Sending,
    Sent,
    Refused,
    Stopped,
}

public static class PayoutErrorCodes
{
    public const string Unknown = "payouts.unknown";
    public const string UnknownPlace = "payouts.unknown_place";
    public const string NoPlace = "payouts.no_place";
    public const string PlaceWaits = "payouts.place_waits";
    public const string TooLittle = "payouts.too_little";
    public const string OneOnItsWay = "payouts.one_on_its_way";
    public const string AlreadyDecided = "payouts.already_decided";
    public const string OwnPayout = "payouts.own_payout";
    public const string UnknownWay = "payouts.unknown_way";
    public const string AccountClosed = "payouts.account_closed";
    public const string Closed = "payouts.closed";
}

public sealed class Payout : AggregateRoot<PayoutId>
{
    public Payout(PayoutId id, Guid accountId, long paisa, bool isAsked, bool needsApproval, DateTimeOffset now)
        : base(id)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(paisa);
        (AccountId, Paisa, IsAsked, MadeAt) = (accountId, paisa, isAsked, now);
        State = needsApproval ? PayoutState.Approval : PayoutState.Sending;
    }

    private Payout()
    {
    }

    public Guid AccountId { get; private set; }

    public long Paisa { get; private set; }

    public bool IsAsked { get; private set; }

    public PayoutState State { get; private set; }

    public Guid? PlaceId { get; private set; }

    public string? Way { get; private set; }

    public string? LastDigits { get; private set; }

    public DateTimeOffset MadeAt { get; private set; }

    public Guid? DecidedBy { get; private set; }

    public DateTimeOffset? DecidedAt { get; private set; }

    public DateTimeOffset? EndedAt { get; private set; }

    public bool IsLiving => State is PayoutState.Approval or PayoutState.Sending;

    public void SendTo(PayoutPlace place)
    {
        ArgumentNullException.ThrowIfNull(place);
        (PlaceId, Way, LastDigits) = (place.Id.Value, place.Way, place.LastDigits);
    }

    public Result Approve(Guid person, DateTimeOffset now) => Decide(person, PayoutState.Sending, now);

    public Result Stop(Guid person, DateTimeOffset now)
    {
        var decided = Decide(person, PayoutState.Stopped, now);

        if (decided.Succeeded)
        {
            EndedAt = now;
        }

        return decided;
    }

    public bool End(bool isSent, DateTimeOffset now)
    {
        if (State != PayoutState.Sending)
        {
            return false;
        }

        (State, EndedAt) = (isSent ? PayoutState.Sent : PayoutState.Refused, now);
        return true;
    }

    private Result Decide(Guid person, PayoutState state, DateTimeOffset now)
    {
        if (State != PayoutState.Approval)
        {
            return new Error(PayoutErrorCodes.AlreadyDecided, ErrorKind.Conflict);
        }

        if (person == AccountId)
        {
            return new Error(PayoutErrorCodes.OwnPayout, ErrorKind.Forbidden);
        }

        (State, DecidedBy, DecidedAt) = (state, person, now);
        return Result.Success();
    }
}
