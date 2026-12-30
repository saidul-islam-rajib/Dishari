using Platform.Domain;

namespace Platform.Payments.Domain.Bank;

public readonly record struct BankLineId(Guid Value) : IEntityId<BankLineId>
{
    public static BankLineId From(Guid value) => new(value);
}

public enum BankLineState
{
    Open,
    Used,
    SetAside,
}

public static class BankErrorCodes
{
    public const string UnknownLine = "bank_list.unknown_line";
    public const string UnknownFormat = "bank_list.unknown_format";
    public const string BrokenRow = "bank_list.broken_row";
    public const string TooManyRows = "bank_list.too_many_rows";
    public const string ChangedRow = "bank_list.changed_row";
    public const string AlreadyUsed = "bank_list.already_used";
    public const string UnknownReference = "bank_list.unknown_reference";
    public const string OtherAmount = "bank_list.other_amount";
    public const string NotMoneyIn = "bank_list.not_money_in";
}

public sealed class BankLine : AggregateRoot<BankLineId>
{
    public BankLine(BankLineId id, string bankNumber, DateOnly day, string text, long paisa, Guid addedBy, DateTimeOffset now)
        : base(id) =>
        (BankNumber, Day, Text, Paisa, AddedBy, AddedAt) = (bankNumber, day, text, paisa, addedBy, now);

    private BankLine()
    {
    }

    public string BankNumber { get; private set; } = string.Empty;

    public DateOnly Day { get; private set; }

    public string Text { get; private set; } = string.Empty;

    public long Paisa { get; private set; }

    public BankLineState State { get; private set; }

    public Guid? SubjectId { get; private set; }

    public string? Note { get; private set; }

    public Guid AddedBy { get; private set; }

    public DateTimeOffset AddedAt { get; private set; }

    public Guid? DecidedBy { get; private set; }

    public DateTimeOffset? DecidedAt { get; private set; }

    public bool Says(DateOnly day, string text, long paisa) => Day == day && Text == text && Paisa == paisa;

    public Result Use(Guid subject, Guid? person, DateTimeOffset now)
    {
        if (State == BankLineState.Used)
        {
            return new Error(BankErrorCodes.AlreadyUsed, ErrorKind.Conflict);
        }

        (State, SubjectId, DecidedBy, DecidedAt) = (BankLineState.Used, subject, person, now);
        return Result.Success();
    }

    public void NoteDown(string note) => Note = note;

    public Result SetAside(Guid person, DateTimeOffset now)
    {
        if (State != BankLineState.Open)
        {
            return new Error(BankErrorCodes.AlreadyUsed, ErrorKind.Conflict);
        }

        (State, DecidedBy, DecidedAt) = (BankLineState.SetAside, person, now);
        return Result.Success();
    }
}
