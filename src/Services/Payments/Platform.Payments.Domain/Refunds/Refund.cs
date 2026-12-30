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
    Decided,
}

public enum RefundRoute
{
    Company,
    ByHand,
    Place,
}

public enum RefundState
{
    Approval,
    Sending,
    Sent,
    Moved,
    Stopped,
}

public static class RefundErrorCodes
{
    public const string Unknown = "refunds.unknown";
    public const string NothingPaid = "refunds.nothing_paid";
    public const string TooMuch = "refunds.too_much";
    public const string AlreadyDecided = "refunds.already_decided";
    public const string SecondPersonNeeded = "refunds.second_person_needed";
    public const string NotByHand = "refunds.not_by_hand";
}

public sealed record RefundOf(string Kind, Guid OrderId, Guid PersonId, Guid? ChargeId, Guid? TryId);

public sealed class Refund : AggregateRoot<RefundId>
{
    public Refund(RefundId id, RefundOf of, long paisa, RefundCause cause, Purpose from, RefundRoute route, DateTimeOffset now)
        : base(id)
    {
        ArgumentNullException.ThrowIfNull(of);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(paisa);
        (Kind, OrderId, PersonId, ChargeId, TryId) = of;
        (Paisa, Cause, From, Route, MadeAt, State) = (paisa, cause, from, route, now, RefundState.Sending);
    }

    private Refund()
    {
    }

    public string Kind { get; private set; } = string.Empty;

    public Guid OrderId { get; private set; }

    public Guid PersonId { get; private set; }

    public Guid? ChargeId { get; private set; }

    public Guid? TryId { get; private set; }

    public long Paisa { get; private set; }

    public RefundCause Cause { get; private set; }

    public Purpose From { get; private set; }

    public RefundRoute Route { get; private set; }

    public RefundState State { get; private set; }

    public string? Reason { get; private set; }

    public Guid? AskedBy { get; private set; }

    public DateTimeOffset MadeAt { get; private set; }

    public Guid? DecidedBy { get; private set; }

    public DateTimeOffset? DecidedAt { get; private set; }

    public DateTimeOffset? EndedAt { get; private set; }

    public Pot Pot => new(From, From == Purpose.OwedByPerson ? PersonId : null);

    public void AskFor(Guid member, string reason, bool needsApproval)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        (AskedBy, Reason) = (member, reason);
        State = needsApproval ? RefundState.Approval : State;
    }

    public Result Approve(Guid member, Purpose from, DateTimeOffset now)
    {
        if (State != RefundState.Approval)
        {
            return new Error(RefundErrorCodes.AlreadyDecided, ErrorKind.Conflict);
        }

        if (member == AskedBy || member == PersonId)
        {
            return new Error(RefundErrorCodes.SecondPersonNeeded, ErrorKind.Forbidden);
        }

        (State, From, DecidedBy, DecidedAt) = (RefundState.Sending, from, member, now);
        return Result.Success();
    }

    public Result Stop(Guid member, DateTimeOffset now)
    {
        if (State != RefundState.Approval)
        {
            return new Error(RefundErrorCodes.AlreadyDecided, ErrorKind.Conflict);
        }

        (State, DecidedBy, DecidedAt, EndedAt) = (RefundState.Stopped, member, now, now);
        return Result.Success();
    }

    public bool End(bool isSent, DateTimeOffset now)
    {
        if (State != RefundState.Sending)
        {
            return false;
        }

        (State, EndedAt) = (isSent ? RefundState.Sent : RefundState.Moved, now);
        return true;
    }
}
