using Platform.Domain;

namespace Platform.Payments.Domain.Company;

public readonly record struct CompanyAccountId(Guid Value) : IEntityId<CompanyAccountId>
{
    public static CompanyAccountId From(Guid value) => new(value);
}

public enum CompanyAccountState
{
    Asked,
    Testing,
    InUse,
    Old,
    Refused,
    Failed,
}

public static class CompanyErrorCodes
{
    public const string UnknownAccount = "company.unknown_account";
    public const string AlreadyAsked = "company.already_asked";
    public const string AlreadyDecided = "company.already_decided";
    public const string SecondPersonNeeded = "company.second_person_needed";
    public const string Closed = "company.closed";
}

public sealed class CompanyAccount : AggregateRoot<CompanyAccountId>
{
    public CompanyAccount(CompanyAccountId id, byte[] content, string lastDigits, string bank, Guid askedBy, DateTimeOffset now)
        : base(id) =>
        (Content, LastDigits, Bank, AskedBy, AskedAt) = (content, lastDigits, bank, askedBy, now);

    private CompanyAccount()
    {
    }

    public byte[] Content { get; private set; } = [];

    public string LastDigits { get; private set; } = string.Empty;

    public string Bank { get; private set; } = string.Empty;

    public CompanyAccountState State { get; private set; }

    public Guid AskedBy { get; private set; }

    public DateTimeOffset AskedAt { get; private set; }

    public Guid? DecidedBy { get; private set; }

    public DateTimeOffset? DecidedAt { get; private set; }

    public DateTimeOffset? InUseAt { get; private set; }

    public DateTimeOffset? EndedAt { get; private set; }

    public bool IsWaiting => State is CompanyAccountState.Asked or CompanyAccountState.Testing;

    public Result Approve(Guid person, DateTimeOffset now) => Decide(person, CompanyAccountState.Testing, now);

    public Result Refuse(Guid person, DateTimeOffset now)
    {
        if (State != CompanyAccountState.Asked)
        {
            return new Error(CompanyErrorCodes.AlreadyDecided, ErrorKind.Conflict);
        }

        (State, DecidedBy, DecidedAt, EndedAt) = (CompanyAccountState.Refused, person, now, now);
        return Result.Success();
    }

    public void FinishTest(bool arrived, DateTimeOffset now)
    {
        if (State != CompanyAccountState.Testing)
        {
            return;
        }

        State = arrived ? CompanyAccountState.InUse : CompanyAccountState.Failed;

        if (arrived)
        {
            InUseAt = now;
        }
        else
        {
            EndedAt = now;
        }
    }

    public void Replace(DateTimeOffset now)
    {
        if (State == CompanyAccountState.InUse)
        {
            (State, EndedAt) = (CompanyAccountState.Old, now);
        }
    }

    private Result Decide(Guid person, CompanyAccountState state, DateTimeOffset now)
    {
        if (State != CompanyAccountState.Asked)
        {
            return new Error(CompanyErrorCodes.AlreadyDecided, ErrorKind.Conflict);
        }

        if (person == AskedBy)
        {
            return new Error(CompanyErrorCodes.SecondPersonNeeded, ErrorKind.Forbidden);
        }

        (State, DecidedBy, DecidedAt) = (state, person, now);
        return Result.Success();
    }
}
