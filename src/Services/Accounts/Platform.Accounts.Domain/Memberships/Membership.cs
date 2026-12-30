using Platform.Accounts.Domain.Accounts;
using Platform.Domain;

namespace Platform.Accounts.Domain.Memberships;

public readonly record struct MembershipId(Guid Value) : IEntityId<MembershipId>
{
    public static MembershipId From(Guid value) => new(value);
}

public enum MembershipState
{
    Asked,
    Approved,
    Refused,
    Removed,
}

public static class MembershipErrorCodes
{
    public const string UnknownType = "memberships.unknown_type";
    public const string Unknown = "memberships.unknown";
    public const string NotApproved = "memberships.not_approved";
    public const string AlreadyAsked = "memberships.already_asked";
    public const string NotWaiting = "memberships.not_waiting";
    public const string DecidedElsewhere = "memberships.decided_elsewhere";
    public const string IsSelf = "memberships.is_self";
}

public sealed record MembershipDecided(
    Guid EventId,
    DateTimeOffset OccurredAt,
    AccountId AccountId,
    string Type,
    bool Approved) : DomainEvent(EventId, OccurredAt);

public sealed class Membership : AggregateRoot<MembershipId>
{
    private Membership(MembershipId id, AccountId accountId, string type, DateTimeOffset now)
        : base(id)
    {
        AccountId = accountId;
        Type = type;
        AskedAt = now;
    }

    private Membership()
    {
    }

    public AccountId AccountId { get; private set; }

    public string Type { get; private set; } = string.Empty;

    public MembershipState State { get; private set; }

    public DateTimeOffset AskedAt { get; private set; }

    public DateTimeOffset? DecidedAt { get; private set; }

    public string? Reason { get; private set; }

    public static Membership Ask(MembershipId id, AccountId accountId, string type, DateTimeOffset now) =>
        new(id, accountId, type, now);

    public Result<Unit> AskAgain(DateTimeOffset now)
    {
        if (State is MembershipState.Asked or MembershipState.Approved)
        {
            return new Error(MembershipErrorCodes.AlreadyAsked, ErrorKind.Conflict);
        }

        State = MembershipState.Asked;
        AskedAt = now;
        DecidedAt = null;
        Reason = null;
        return Unit.Value;
    }

    public Result<Unit> Decide(bool approve, string? reason, Guid eventId, DateTimeOffset now) =>
        State == MembershipState.Asked
            ? Change(approve ? MembershipState.Approved : MembershipState.Refused, reason, eventId, now)
            : new Error(MembershipErrorCodes.NotWaiting, ErrorKind.Conflict);

    public Result<Unit> Remove(string? reason, Guid eventId, DateTimeOffset now) =>
        State == MembershipState.Approved
            ? Change(MembershipState.Removed, reason, eventId, now)
            : new Error(MembershipErrorCodes.NotApproved, ErrorKind.Conflict);

    private Result<Unit> Change(MembershipState state, string? reason, Guid eventId, DateTimeOffset now)
    {
        State = state;
        Reason = reason?.Trim();
        DecidedAt = now;
        Raise(new MembershipDecided(eventId, now, AccountId, Type, state == MembershipState.Approved));
        return Unit.Value;
    }
}
