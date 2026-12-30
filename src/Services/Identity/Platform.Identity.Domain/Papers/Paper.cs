using Platform.Domain;
using Platform.Identity.Domain.Riders;
using Platform.Identity.Domain.Rules;

namespace Platform.Identity.Domain.Papers;

public readonly record struct PaperId(Guid Value) : IEntityId<PaperId>
{
    public static PaperId From(Guid value) => new(value);
}

public static class PaperErrorCodes
{
    public const string Unknown = "papers.unknown";
    public const string NumberNeeded = "papers.number_needed";
    public const string WrongNumber = "papers.wrong_number";
    public const string LastDayNeeded = "papers.last_day_needed";
    public const string Ended = "papers.ended";
    public const string WrongPictures = "papers.wrong_pictures";
    public const string UnknownPicture = "papers.unknown_picture";
    public const string NotAPicture = "papers.not_a_picture";
    public const string TooLarge = "papers.too_large";
    public const string TooManyPictures = "papers.too_many_pictures";
    public const string UsedElsewhere = "papers.used_elsewhere";
    public const string HeldElsewhere = "papers.held_elsewhere";
    public const string Decided = "papers.decided";
}

public enum PaperState
{
    Given,
    Waiting,
    Accepted,
    Refused,
    Replaced,
}

public sealed record SidePicture(PaperSide Side, Guid Picture);

public sealed record PaperRefusal(string Reason, string? Note);

public sealed record PaperDetails
{
    public required string Kind { get; init; }

    public VehicleId? VehicleId { get; init; }

    public byte[]? NumberContent { get; init; }

    public byte[]? NumberIndex { get; init; }

    public DateOnly? LastDay { get; init; }

    public required IReadOnlyList<SidePicture> Pictures { get; init; }
}

public sealed class Paper : AggregateRoot<PaperId>
{
    public Paper(PaperId id, Guid accountId, PaperDetails details, bool isWaiting, DateTimeOffset now)
        : base(id)
    {
        ArgumentNullException.ThrowIfNull(details);
        AccountId = accountId;
        Kind = details.Kind;
        VehicleId = details.VehicleId;
        NumberContent = details.NumberContent;
        NumberIndex = details.NumberIndex;
        LastDay = details.LastDay;
        Pictures = [.. details.Pictures];
        GivenAt = now;
        State = isWaiting ? PaperState.Waiting : PaperState.Given;
    }

    private Paper()
    {
    }

    public Guid AccountId { get; private set; }

    public string Kind { get; private set; } = string.Empty;

    public VehicleId? VehicleId { get; private set; }

    public PaperState State { get; private set; }

    public byte[]? NumberContent { get; private set; }

    public byte[]? NumberIndex { get; private set; }

    public byte[]? HeldNumber { get; private set; }

    public DateOnly? LastDay { get; private set; }

    public IReadOnlyList<SidePicture> Pictures { get; private set; } = [];

    public DateTimeOffset GivenAt { get; private set; }

    public DateTimeOffset? EndedAt { get; private set; }

    public DateTimeOffset? DecidedAt { get; private set; }

    public Guid? DecidedBy { get; private set; }

    public string? RefusalReason { get; private set; }

    public string? RefusalNote { get; private set; }

    public PaperRefusal? Refusal => RefusalReason is null ? null : new PaperRefusal(RefusalReason, RefusalNote);

    public bool IsPending => State is PaperState.Given or PaperState.Waiting;

    public void Send()
    {
        if (State == PaperState.Given)
        {
            State = PaperState.Waiting;
        }
    }

    public void GiveBack()
    {
        if (State == PaperState.Waiting)
        {
            State = PaperState.Given;
        }
    }

    public void Replace(DateTimeOffset now)
    {
        State = PaperState.Replaced;
        HeldNumber = null;
        EndedAt = now;
    }

    public void Accept(DateOnly? lastDay, bool holdsNumber, Guid by, DateTimeOffset now)
    {
        State = PaperState.Accepted;
        LastDay = lastDay;
        HeldNumber = holdsNumber ? NumberIndex : null;
        DecidedBy = by;
        DecidedAt = now;
    }

    public void Refuse(PaperRefusal refusal, Guid by, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(refusal);
        State = PaperState.Refused;
        RefusalReason = refusal.Reason;
        RefusalNote = refusal.Note;
        DecidedBy = by;
        DecidedAt = now;
        EndedAt = now;
    }

    public bool IsGood(DateOnly today) => State == PaperState.Accepted && (LastDay is not { } last || last >= today);

    public bool IsOf(string kind, VehicleId? vehicle) => Kind == kind && VehicleId == vehicle;
}
