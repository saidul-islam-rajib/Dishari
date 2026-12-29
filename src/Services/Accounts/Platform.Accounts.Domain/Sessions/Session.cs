using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Domain.Phones;
using Platform.Domain;

namespace Platform.Accounts.Domain.Sessions;

public readonly record struct SessionId(Guid Value) : IEntityId<SessionId>
{
    public static SessionId From(Guid value) => new(value);
}

public enum SessionEnd
{
    SignedOut,
    SignedInAgain,
    TokenMisused,
    AccountMoved,
    Blocked,
}

public sealed record SessionEnded(Guid EventId, DateTimeOffset OccurredAt, SessionId SessionId, AccountId AccountId)
    : DomainEvent(EventId, OccurredAt);

public static class SessionErrorCodes
{
    public const string Ended = "sessions.ended";
    public const string Unknown = "sessions.unknown";
}

public sealed class Session : AggregateRoot<SessionId>
{
    private Session(SessionId id, AccountId accountId, PhoneId? phoneId, bool twoSteps, DateTimeOffset now)
        : base(id)
    {
        AccountId = accountId;
        PhoneId = phoneId;
        TwoSteps = twoSteps;
        StartedAt = now;
        LastUsedAt = now;
    }

    private Session()
    {
    }

    public AccountId AccountId { get; private set; }

    public PhoneId? PhoneId { get; private set; }

    public bool TwoSteps { get; private set; }

    public string? ActingAs { get; private set; }

    public DateTimeOffset StartedAt { get; private set; }

    public DateTimeOffset LastUsedAt { get; private set; }

    public DateTimeOffset? EndedAt { get; private set; }

    public SessionEnd? EndedBy { get; private set; }

    public bool IsOpen => EndedAt is null;

    public static Session Start(
        SessionId id,
        AccountId accountId,
        PhoneId? phoneId,
        bool twoSteps,
        DateTimeOffset now) => new(id, accountId, phoneId, twoSteps, now);

    public Result<Unit> Use(DateTimeOffset now)
    {
        if (!IsOpen)
        {
            return new Error(SessionErrorCodes.Ended, ErrorKind.Unauthenticated);
        }

        LastUsedAt = now;
        return Unit.Value;
    }

    public void ActAs(string type) => ActingAs = type;

    public void End(SessionEnd reason, Guid eventId, DateTimeOffset now)
    {
        if (!IsOpen)
        {
            return;
        }

        EndedAt = now;
        EndedBy = reason;
        Raise(new SessionEnded(eventId, now, Id, AccountId));
    }
}
