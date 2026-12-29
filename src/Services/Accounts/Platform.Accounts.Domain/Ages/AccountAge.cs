using Platform.Accounts.Domain.Accounts;
using Platform.Domain;

namespace Platform.Accounts.Domain.Ages;

public static class AgeErrorCodes
{
    public const string NumberNeeded = "ages.number_needed";
    public const string AlreadyStated = "ages.already_stated";
    public const string WrongDate = "ages.wrong_date";
    public const string NoGuardianNeeded = "ages.no_guardian_needed";
    public const string OwnNumber = "ages.own_number";
    public const string GuardianTooYoung = "ages.guardian_too_young";
    public const string UnknownChild = "ages.unknown_child";
}

public sealed record AccountAgeChanged(
    Guid EventId,
    DateTimeOffset OccurredAt,
    AccountId AccountId,
    DateTimeOffset? AdultAt,
    bool HasGuardian,
    bool HasNumber,
    int Version) : DomainEvent(EventId, OccurredAt);

public sealed class AccountAge : AggregateRoot<AccountId>
{
    private AccountAge(AccountId id, DateTimeOffset? adultAt, DateTimeOffset now)
        : base(id)
    {
        AdultAt = adultAt;
        StatedAt = now;
    }

    private AccountAge()
    {
    }

    public DateTimeOffset? AdultAt { get; private set; }

    public DateTimeOffset StatedAt { get; private set; }

    public byte[]? GuardianContent { get; private set; }

    public byte[]? GuardianIndex { get; private set; }

    public DateTimeOffset? GuardianAgreedAt { get; private set; }

    public bool HasNumber { get; private set; } = true;

    public int Version { get; private set; }

    public static AccountAge State(AccountId id, DateTimeOffset adultAt, Guid eventId, DateTimeOffset now)
    {
        var age = new AccountAge(id, adultAt > now ? adultAt.ToUniversalTime() : null, now);
        age.Announce(eventId, now);
        return age;
    }

    public bool IsMinor(DateTimeOffset now) => AdultAt > now;

    public void AcceptGuardian(ProtectedContact number, Guid eventId, DateTimeOffset now)
    {
        MoveGuardian(number);
        GuardianAgreedAt = now;
        Announce(eventId, now);
    }

    public void MoveGuardian(ProtectedContact number)
    {
        ArgumentNullException.ThrowIfNull(number);
        GuardianContent = number.Content;
        GuardianIndex = number.Index;
    }

    public void LoseGuardian(Guid eventId, DateTimeOffset now)
    {
        GuardianContent = null;
        GuardianIndex = null;
        GuardianAgreedAt = null;
        Announce(eventId, now);
    }

    public void FollowNumber(bool hasNumber, Guid eventId, DateTimeOffset now)
    {
        if (HasNumber == hasNumber)
        {
            return;
        }

        HasNumber = hasNumber;
        Announce(eventId, now);
    }

    private void Announce(Guid eventId, DateTimeOffset now)
    {
        Version++;
        Raise(new AccountAgeChanged(eventId, now, Id, AdultAt, GuardianAgreedAt is not null, HasNumber, Version));
    }
}
