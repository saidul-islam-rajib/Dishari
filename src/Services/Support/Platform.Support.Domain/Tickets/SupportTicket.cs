using Platform.Domain;

namespace Platform.Support.Domain.Tickets;

public readonly record struct SupportTicketId(Guid Value) : IEntityId<SupportTicketId>
{
    public static SupportTicketId From(Guid value) => new(value);
}

public static class TicketErrorCodes
{
    public const string Unknown = "tickets.unknown";
    public const string TooMany = "tickets.too_many";
    public const string TooManyMessages = "tickets.too_many_messages";
    public const string NumberNeeded = "tickets.number_needed";
    public const string NameNeeded = "tickets.name_needed";
    public const string NotYours = "tickets.not_yours";
    public const string Closed = "tickets.closed";
    public const string UnknownMember = "tickets.unknown_member";
}

public enum TicketKind
{
    Hurt,
    Safety,
    Danger,
    Account,
    App,
    Fake,
    Other,
}

public enum TicketState
{
    Open,
    Answered,
    Closed,
}

public sealed record TicketAsk(TicketKind Kind, byte[]? NumberContent, DateTimeOffset AnswerBy);

public sealed class SupportTicket : AggregateRoot<SupportTicketId>
{
    public SupportTicket(SupportTicketId id, long number, Guid accountId, TicketAsk ask, DateTimeOffset now)
        : base(id)
    {
        ArgumentNullException.ThrowIfNull(ask);
        Number = number;
        AccountId = accountId;
        Kind = ask.Kind;
        NumberContent = ask.NumberContent;
        AnswerBy = ask.AnswerBy;
        OpenedAt = now;
        ChangedAt = now;
    }

    private SupportTicket()
    {
    }

    public long Number { get; private set; }

    public Guid AccountId { get; private set; }

    public TicketKind Kind { get; private set; }

    public TicketState State { get; private set; }

    public byte[]? NumberContent { get; private set; }

    public Guid? InCharge { get; private set; }

    public DateTimeOffset OpenedAt { get; private set; }

    public DateTimeOffset ChangedAt { get; private set; }

    public DateTimeOffset? AnswerBy { get; private set; }

    public DateTimeOffset? LateAt { get; private set; }

    public DateTimeOffset? ClosedAt { get; private set; }

    public bool HasLeft { get; private set; }

    public bool IsLate(DateTimeOffset now) => State == TicketState.Open && AnswerBy < now;

    public void Leave() => HasLeft = true;

    public void Give(Guid member) => InCharge = member;

    public void PassLate(DateTimeOffset now) => LateAt = now;

    public Result<Unit> CheckTurn(Guid member)
    {
        if (State == TicketState.Closed)
        {
            return new Error(TicketErrorCodes.Closed, ErrorKind.Conflict);
        }

        return InCharge == member ? Unit.Value : new Error(TicketErrorCodes.NotYours, ErrorKind.Conflict);
    }

    public bool CanGoOn(DateTimeOffset now, TimeSpan reopenWithin) =>
        State != TicketState.Closed || ClosedAt + reopenWithin >= now;

    public bool Ask(DateTimeOffset answerBy, DateTimeOffset now)
    {
        var wasClosed = State == TicketState.Closed;

        if (State != TicketState.Open)
        {
            AnswerBy = answerBy;
            LateAt = null;
        }

        State = TicketState.Open;
        ClosedAt = null;
        ChangedAt = now;
        return wasClosed;
    }

    public void Answer(DateTimeOffset now)
    {
        State = TicketState.Answered;
        AnswerBy = null;
        ChangedAt = now;
    }

    public void Close(DateTimeOffset now)
    {
        State = TicketState.Closed;
        AnswerBy = null;
        ClosedAt = now;
        ChangedAt = now;
    }
}
