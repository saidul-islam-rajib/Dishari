using Platform.Domain;

namespace Platform.Support.Domain.Contacts;

public readonly record struct EmergencyContactId(Guid Value) : IEntityId<EmergencyContactId>
{
    public static EmergencyContactId From(Guid value) => new(value);
}

public static class ContactErrorCodes
{
    public const string TooMany = "contacts.too_many";
    public const string OwnNumber = "contacts.own_number";
    public const string NumberNeeded = "contacts.number_needed";
    public const string Known = "contacts.known";
    public const string Unknown = "contacts.unknown";
    public const string AskedTooOften = "contacts.asked_too_often";
    public const string StoppedBefore = "contacts.stopped_before";
    public const string NotWaiting = "contacts.not_waiting";
    public const string WrongCode = "contacts.wrong_code";
    public const string CodeOver = "contacts.code_over";
}

public enum ContactState
{
    Waiting,
    Agreed,
    Stopped,
}

public sealed record HiddenNumber(byte[] Content, byte[] Index);

public sealed record CodeLimits(TimeSpan Lifetime, int Tries);

public sealed record HiddenKey(byte[] Content, byte[] Index);

public sealed record ContactCodeWanted(Guid EventId, DateTimeOffset OccurredAt, EmergencyContactId ContactId)
    : DomainEvent(EventId, OccurredAt);

public sealed class EmergencyContact : AggregateRoot<EmergencyContactId>
{
    public EmergencyContact(EmergencyContactId id, Guid accountId, string name, HiddenNumber number, HiddenKey stopKey)
        : base(id)
    {
        ArgumentNullException.ThrowIfNull(number);
        ArgumentNullException.ThrowIfNull(stopKey);
        AccountId = accountId;
        Name = name;
        NumberContent = number.Content;
        NumberIndex = number.Index;
        StopContent = stopKey.Content;
        StopIndex = stopKey.Index;
    }

    private EmergencyContact()
    {
    }

    public Guid AccountId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public byte[] NumberContent { get; private set; } = [];

    public byte[] NumberIndex { get; private set; } = [];

    public byte[] StopContent { get; private set; } = [];

    public byte[] StopIndex { get; private set; } = [];

    public ContactState State { get; private set; }

    public byte[] CodeContent { get; private set; } = [];

    public int TriesLeft { get; private set; }

    public DateTimeOffset AskedAt { get; private set; }

    public DateTimeOffset CodeEndsAt { get; private set; }

    public string Language { get; private set; } = string.Empty;

    public byte[] AskedByContent { get; private set; } = [];

    public DateTimeOffset? AnsweredAt { get; private set; }

    public bool HasOpenCode(DateTimeOffset now) => State == ContactState.Waiting && TriesLeft > 0 && now < CodeEndsAt;

    public void Ask(byte[] code, byte[] askedBy, string language, CodeLimits limits, Guid eventId, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(limits);
        CodeContent = code;
        AskedByContent = askedBy;
        Language = language;
        TriesLeft = limits.Tries;
        AskedAt = now;
        CodeEndsAt = now + limits.Lifetime;
        Raise(new ContactCodeWanted(eventId, now, Id));
    }

    public Result<Unit> Agree(bool isRight, DateTimeOffset now)
    {
        if (State != ContactState.Waiting)
        {
            return new Error(ContactErrorCodes.NotWaiting, ErrorKind.Conflict);
        }

        if (!HasOpenCode(now))
        {
            return new Error(ContactErrorCodes.CodeOver, ErrorKind.Invalid, "code");
        }

        if (!isRight)
        {
            TriesLeft--;
            return TriesLeft == 0
                ? new Error(ContactErrorCodes.CodeOver, ErrorKind.Invalid, "code")
                : new Error(
                    ContactErrorCodes.WrongCode,
                    ErrorKind.Invalid,
                    "code",
                    new Dictionary<string, object> { ["triesLeft"] = TriesLeft });
        }

        Answer(ContactState.Agreed, now);
        return Unit.Value;
    }

    public void Stop(DateTimeOffset now)
    {
        if (State != ContactState.Stopped)
        {
            Answer(ContactState.Stopped, now);
        }
    }

    private void Answer(ContactState state, DateTimeOffset now)
    {
        State = state;
        AnsweredAt = now;
        CodeContent = [];
        AskedByContent = [];
        TriesLeft = 0;
    }
}
