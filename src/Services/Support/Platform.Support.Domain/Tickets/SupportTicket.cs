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
    public const string UnknownRide = "tickets.unknown_ride";
    public const string WrongComplaint = "tickets.wrong_complaint";
    public const string NoSecondLook = "tickets.no_second_look";
    public const string DecidedFirst = "tickets.decided_first";
    public const string OwnCase = "tickets.own_case";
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
    Ride,
}

public enum TicketState
{
    Open,
    Answered,
    Closed,
}

public sealed record TicketAsk(TicketKind Kind, byte[]? NumberContent, DateTimeOffset AnswerBy, RideComplaint? Ride = null);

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
        TripId = ask.Ride?.TripId;
        Complaint = ask.Ride?.Complaint;
        IsSerious = ask.Ride?.IsSerious ?? ask.Kind == TicketKind.Hurt;
        OtherId = ask.Ride?.OtherId;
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

    public Guid? TripId { get; private set; }

    public string? Complaint { get; private set; }

    public bool IsSerious { get; private set; }

    public Guid? OtherId { get; private set; }

    public bool IsSecondLook { get; private set; }

    public Guid? DecidedBy { get; private set; }

    public bool MayAskAgain(DateTimeOffset now, TimeSpan within) =>
        TripId is not null && !IsSecondLook && DecidedBy is not null && State != TicketState.Open && CanGoOn(now, within);

    public bool IsLate(DateTimeOffset now) => State == TicketState.Open && AnswerBy < now;

    public void Leave() => HasLeft = true;

    public void ForgetOther() => OtherId = null;

    public Error? RefuseOf(Guid member) =>
        member == AccountId || member == OtherId ? new Error(TicketErrorCodes.OwnCase, ErrorKind.Conflict, "to")
        : IsSecondLook && member == DecidedBy ? new Error(TicketErrorCodes.DecidedFirst, ErrorKind.Conflict, "to")
        : null;

    public void Give(Guid member) => InCharge = member;

    public void LookAgain(DateTimeOffset answerBy, DateTimeOffset now)
    {
        Ask(answerBy, now);
        IsSecondLook = true;
        InCharge = null;
    }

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
        DecidedBy = IsSecondLook ? DecidedBy : InCharge;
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
