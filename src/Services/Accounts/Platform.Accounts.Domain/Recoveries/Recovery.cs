using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Domain.Phones;
using Platform.Domain;

namespace Platform.Accounts.Domain.Recoveries;

public readonly record struct RecoveryId(Guid Value) : IEntityId<RecoveryId>
{
    public static RecoveryId From(Guid value) => new(value);
}

public static class RecoveryErrorCodes
{
    public const string Unknown = "recoveries.unknown";
    public const string AlreadyDecided = "recoveries.already_decided";
    public const string Expired = "recoveries.expired";
    public const string TooEarly = "recoveries.too_early";
    public const string NoAccount = "recoveries.no_account";
}

public sealed record RecoveryClaim(ProtectedContact OldNumber, ProtectedContact NewNumber, PersonName Name, string? Note)
{
    public const int MaximumNoteLength = 500;
}

public sealed record RecoveryPeriod(TimeSpan Wait, TimeSpan Lifetime);

public sealed record RecoveryRequested(Guid EventId, DateTimeOffset OccurredAt, RecoveryId RecoveryId)
    : DomainEvent(EventId, OccurredAt);

public sealed class Recovery : AggregateRoot<RecoveryId>
{
    private Recovery(
        RecoveryId id,
        AccountId? accountId,
        PhoneId phoneId,
        RecoveryClaim claim,
        RecoveryPeriod period,
        DateTimeOffset now)
        : base(id)
    {
        AccountId = accountId;
        PhoneId = phoneId;
        OldNumberContent = claim.OldNumber.Content;
        NewNumberContent = claim.NewNumber.Content;
        NewNumberIndex = claim.NewNumber.Index;
        Name = claim.Name.Value;
        Note = claim.Note;
        RequestedAt = now;
        DecidableFrom = now + period.Wait;
        ExpiresAt = DecidableFrom + period.Lifetime;
    }

    private Recovery()
    {
    }

    public AccountId? AccountId { get; private set; }

    public PhoneId PhoneId { get; private set; }

    public byte[] OldNumberContent { get; private set; } = [];

    public byte[] NewNumberContent { get; private set; } = [];

    public byte[] NewNumberIndex { get; private set; } = [];

    public string Name { get; private set; } = string.Empty;

    public string? Note { get; private set; }

    public DateTimeOffset RequestedAt { get; private set; }

    public DateTimeOffset DecidableFrom { get; private set; }

    public DateTimeOffset ExpiresAt { get; private set; }

    public DateTimeOffset? ObjectedAt { get; private set; }

    public DateTimeOffset? DecidedAt { get; private set; }

    public bool? Approved { get; private set; }

    public ProtectedContact NewNumber => new(NewNumberContent, NewNumberIndex);

    public static Recovery Request(
        RecoveryId id,
        AccountId? accountId,
        PhoneId phoneId,
        RecoveryClaim claim,
        RecoveryPeriod period,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(claim);
        ArgumentNullException.ThrowIfNull(period);
        var recovery = new Recovery(id, accountId, phoneId, claim, period, now);
        recovery.Raise(new RecoveryRequested(id.Value, now, id));
        return recovery;
    }

    public void RecordObjection(DateTimeOffset now) => ObjectedAt ??= now;

    public Result<Unit> Decide(bool approve, DateTimeOffset now)
    {
        var problem = this switch
        {
            { DecidedAt: not null } => new Error(RecoveryErrorCodes.AlreadyDecided, ErrorKind.Conflict),
            _ when now >= ExpiresAt => new Error(RecoveryErrorCodes.Expired, ErrorKind.Conflict),
            _ when approve && AccountId is null => new Error(RecoveryErrorCodes.NoAccount, ErrorKind.Conflict),
            _ when approve && now < DecidableFrom => new Error(RecoveryErrorCodes.TooEarly, ErrorKind.Conflict),
            _ => null,
        };

        if (problem is not null)
        {
            return problem;
        }

        Approved = approve;
        DecidedAt = now;
        return Unit.Value;
    }
}
