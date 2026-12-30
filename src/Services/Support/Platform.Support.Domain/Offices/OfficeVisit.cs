using Platform.Domain;

namespace Platform.Support.Domain.Offices;

public readonly record struct OfficeVisitId(Guid Value) : IEntityId<OfficeVisitId>
{
    public static OfficeVisitId From(Guid value) => new(value);
}

public static class OfficeErrorCodes
{
    public const string Unknown = "offices.unknown";
    public const string UnknownVisit = "offices.unknown_visit";
    public const string TimeTaken = "offices.time_taken";
    public const string TooManyVisits = "offices.too_many_visits";
    public const string VisitOver = "offices.visit_over";
    public const string VisitsOutside = "offices.visits_outside";
    public const string NotYet = "offices.not_yet";
}

public enum VisitState
{
    Booked,
    Cancelled,
    CancelledByOffice,
    Came,
    Missed,
}

public sealed class OfficeVisit : AggregateRoot<OfficeVisitId>
{
    public OfficeVisit(OfficeVisitId id, long number, Guid accountId, SupportOfficeId officeId, DateTimeOffset startsAt, byte[]? aboutContent)
        : base(id)
    {
        Number = number;
        AccountId = accountId;
        OfficeId = officeId;
        StartsAt = startsAt;
        AboutContent = aboutContent;
    }

    private OfficeVisit()
    {
    }

    public long Number { get; private set; }

    public Guid AccountId { get; private set; }

    public SupportOfficeId OfficeId { get; private set; }

    public DateTimeOffset StartsAt { get; private set; }

    public byte[]? AboutContent { get; private set; }

    public VisitState State { get; private set; }

    public string? Reason { get; private set; }

    public bool IsAhead(DateTimeOffset now) => State == VisitState.Booked && StartsAt > now;

    public Result<Unit> Move(SupportOfficeId officeId, DateTimeOffset startsAt, DateTimeOffset now)
    {
        if (!IsAhead(now))
        {
            return new Error(OfficeErrorCodes.VisitOver, ErrorKind.Conflict, "id");
        }

        OfficeId = officeId;
        StartsAt = startsAt;
        return Unit.Value;
    }

    public Result<Unit> Cancel(DateTimeOffset now, string? officeReason = null)
    {
        if (!IsAhead(now))
        {
            return new Error(OfficeErrorCodes.VisitOver, ErrorKind.Conflict, "id");
        }

        State = officeReason is null ? VisitState.Cancelled : VisitState.CancelledByOffice;
        Reason = officeReason;
        return Unit.Value;
    }

    public Result<Unit> Finish(bool came, DateTimeOffset now, TimeSpan early)
    {
        if (State is VisitState.Cancelled or VisitState.CancelledByOffice)
        {
            return new Error(OfficeErrorCodes.VisitOver, ErrorKind.Conflict, "id");
        }

        if (StartsAt - early > now)
        {
            return new Error(OfficeErrorCodes.NotYet, ErrorKind.Conflict, "id");
        }

        State = came ? VisitState.Came : VisitState.Missed;
        return Unit.Value;
    }
}
