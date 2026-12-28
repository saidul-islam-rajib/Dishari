using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Domain.Phones;
using Platform.Domain;

namespace Platform.Accounts.Domain.Codes;

public readonly record struct CodeRequestId(Guid Value) : IEntityId<CodeRequestId>
{
    public static CodeRequestId From(Guid value) => new(value);
}

public sealed record CodeLimits(TimeSpan Lifetime, int Tries);

public sealed class CodeRequest : AggregateRoot<CodeRequestId>
{
    private CodeRequest(
        CodeRequestId id,
        PhoneId phoneId,
        ProtectedNumber number,
        byte[] code,
        CodeLimits limits,
        DateTimeOffset now)
        : base(id)
    {
        PhoneId = phoneId;
        NumberContent = number.Content;
        NumberIndex = number.Index;
        CodeContent = code;
        TriesLeft = limits.Tries;
        RequestedAt = now;
        ExpiresAt = now + limits.Lifetime;
    }

    private CodeRequest()
    {
    }

    public PhoneId PhoneId { get; private set; }

    public byte[] NumberContent { get; private set; } = [];

    public byte[] NumberIndex { get; private set; } = [];

    public byte[] CodeContent { get; private set; } = [];

    public int TriesLeft { get; private set; }

    public DateTimeOffset RequestedAt { get; private set; }

    public DateTimeOffset ExpiresAt { get; private set; }

    public DateTimeOffset? UsedAt { get; private set; }

    public ProtectedNumber Number => new(NumberContent, NumberIndex);

    public static CodeRequest Start(
        CodeRequestId id,
        PhoneId phoneId,
        ProtectedNumber number,
        byte[] code,
        CodeLimits limits,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(number);
        ArgumentNullException.ThrowIfNull(limits);
        return new CodeRequest(id, phoneId, number, code, limits, now);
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

    public void Use(DateTimeOffset now) => UsedAt = now;

    private Error? FindProblem(DateTimeOffset now) => this switch
    {
        { UsedAt: not null } => new Error(CodeErrorCodes.Used, ErrorKind.Conflict, "code"),
        { TriesLeft: 0 } => new Error(CodeErrorCodes.TooManyTries, ErrorKind.Limited, "code"),
        _ when now >= ExpiresAt => new Error(CodeErrorCodes.Expired, ErrorKind.Invalid, "code"),
        _ => null,
    };
}
