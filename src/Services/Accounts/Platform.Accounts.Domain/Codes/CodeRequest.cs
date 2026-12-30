using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Domain.Phones;
using Platform.Domain;

namespace Platform.Accounts.Domain.Codes;

public readonly record struct CodeRequestId(Guid Value) : IEntityId<CodeRequestId>
{
    public static CodeRequestId From(Guid value) => new(value);
}

public enum CodePurpose
{
    OwnNumber,
    Guardian,
    Backup,
}

public sealed record CodeLimits(TimeSpan Lifetime, int Tries);

public sealed class CodeRequest : AggregateRoot<CodeRequestId>
{
    private CodeRequest(
        CodeRequestId id,
        PhoneId phoneId,
        ContactKind kind,
        ProtectedContact contact,
        byte[] code,
        CodeLimits limits,
        CodePurpose purpose,
        string language,
        DateTimeOffset now)
        : base(id)
    {
        PhoneId = phoneId;
        Kind = kind;
        ContactContent = contact.Content;
        ContactIndex = contact.Index;
        CodeContent = code;
        TriesLeft = limits.Tries;
        Purpose = purpose;
        Language = language;
        RequestedAt = now;
        ExpiresAt = now + limits.Lifetime;
    }

    private CodeRequest()
    {
    }

    public PhoneId PhoneId { get; private set; }

    public ContactKind Kind { get; private set; }

    public byte[] ContactContent { get; private set; } = [];

    public byte[] ContactIndex { get; private set; } = [];

    public byte[] CodeContent { get; private set; } = [];

    public int TriesLeft { get; private set; }

    public CodePurpose Purpose { get; private set; }

    public string Language { get; private set; } = string.Empty;

    public CodeChannel Channel { get; private set; }

    public DateTimeOffset SentAt { get; private set; }

    public int TimesSent { get; private set; }

    public DateTimeOffset RequestedAt { get; private set; }

    public DateTimeOffset ExpiresAt { get; private set; }

    public DateTimeOffset? UsedAt { get; private set; }

    public ProtectedContact Contact => new(ContactContent, ContactIndex);

    public static CodeRequest Start(
        CodeRequestId id,
        PhoneId phoneId,
        ContactKind kind,
        ProtectedContact contact,
        byte[] code,
        CodeLimits limits,
        CodePurpose purpose,
        CodeChannel channel,
        string language,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(contact);
        ArgumentNullException.ThrowIfNull(limits);
        var request = new CodeRequest(id, phoneId, kind, contact, code, limits, purpose, language, now);
        request.Send(channel, id.Value, now);
        return request;
    }

    public bool IsOpen(DateTimeOffset now) => FindProblem(now) is null;

    public Result<Unit> SendAgain(CodeChannel channel, ResendLimits limits, Guid eventId, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(limits);

        if (FindProblem(now) is { } problem)
        {
            return problem;
        }

        if (TimesSent >= limits.Times)
        {
            return new Error(CodeErrorCodes.TooManyRequests, ErrorKind.Limited);
        }

        var wait = SentAt + limits.Wait - now;

        if (wait > TimeSpan.Zero)
        {
            return new Error(
                CodeErrorCodes.TooSoon,
                ErrorKind.Limited,
                details: new Dictionary<string, object> { ["seconds"] = (int)Math.Ceiling(wait.TotalSeconds) });
        }

        ExpiresAt = now + limits.Lifetime;
        Send(channel, eventId, now);
        return Unit.Value;
    }

    public Result<Unit> Check(bool matches, DateTimeOffset now)
    {
        if (FindProblem(now) is { } problem)
        {
            return problem;
        }

        if (matches)
        {
            return Unit.Value;
        }

        TriesLeft--;
        return TriesLeft == 0
            ? new Error(CodeErrorCodes.TooManyTries, ErrorKind.Limited, "code")
            : new Error(
                CodeErrorCodes.Wrong,
                ErrorKind.Invalid,
                "code",
                new Dictionary<string, object> { ["triesLeft"] = TriesLeft });
    }

    public void CountWrongName() => TriesLeft--;

    public void Use(DateTimeOffset now) => UsedAt = now;

    public void Forget(DateTimeOffset now)
    {
        ContactContent = [];
        CodeContent = [];
        UsedAt ??= now;
    }

    private void Send(CodeChannel channel, Guid eventId, DateTimeOffset now)
    {
        Channel = channel;
        SentAt = now;
        TimesSent++;
        Raise(new CodeSendingRequested(eventId, now, Id, channel));
    }

    private Error? FindProblem(DateTimeOffset now) => this switch
    {
        { UsedAt: not null } => new Error(CodeErrorCodes.Used, ErrorKind.Conflict, "code"),
        { TriesLeft: 0 } => new Error(CodeErrorCodes.TooManyTries, ErrorKind.Limited, "code"),
        _ when now >= ExpiresAt => new Error(CodeErrorCodes.Expired, ErrorKind.Invalid, "code"),
        _ => null,
    };
}
