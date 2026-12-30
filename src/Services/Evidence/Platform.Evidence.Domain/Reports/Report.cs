using Platform.Dangers;
using Platform.Domain;
using Platform.Evidence.Domain.Trust;

namespace Platform.Evidence.Domain.Reports;

public readonly record struct ReportId(Guid Value) : IEntityId<ReportId>
{
    public static ReportId From(Guid value) => new(value);
}

public enum ReportState
{
    Waiting,
    Approved,
    Rejected,
    Unsure,
}

public enum FindAnswer
{
    Yes,
    No,
    NotSure,
}

public sealed record Sighting
{
    public required string Type { get; init; }

    public required double Latitude { get; init; }

    public required double Longitude { get; init; }

    public double? AccuracyMetres { get; init; }

    public double? PhoneMetres { get; init; }

    public bool Pretended { get; init; }

    public bool IsMeasured => AccuracyMetres is not null && !Pretended;

    public int? Direction { get; init; }

    public RoadHeight Height { get; init; }

    public string? Note { get; init; }

    public required DateTimeOffset SeenAt { get; init; }
}

public sealed record ReviewPolicy(int UnsureReviewers, bool SecondLook);

public sealed class Report : AggregateRoot<ReportId>
{
    public Report(ReportId id, Guid reporterId, Sighting sighting, IReadOnlyCollection<Guid> files, DateTimeOffset now, ModelFind? find = null)
        : base(id)
    {
        ArgumentNullException.ThrowIfNull(files);
        ReporterId = reporterId;
        Sighting = sighting;
        Spot = new Place(sighting.Latitude, sighting.Longitude);
        Files = [.. files.Order()];
        SentAt = now;
        Find = find;
    }

    private Report()
    {
    }

    public Guid? ReporterId { get; private set; }

    public Sighting Sighting { get; private set; } = null!;

    public IReadOnlyList<Guid> Files { get; private set; } = [];

    public IReadOnlyList<FraudSign> Signs { get; private set; } = [];

    public ModelFind? Find { get; private set; }

    public FindAnswer? Answer { get; private set; }

    public Place Spot { get; private set; } = null!;

    public ReportId? LeadId { get; private set; }

    public ReportId HoleId => LeadId ?? Id;

    public DateTimeOffset? DoubtedAt { get; private set; }

    public int Joined { get; private set; }

    public DateTimeOffset? SeenAgainAt { get; private set; }

    public DateTimeOffset SentAt { get; private set; }

    public ReportState State { get; private set; }

    public Guid? HolderId { get; private set; }

    public DateTimeOffset? HeldUntil { get; private set; }

    public int Decisions { get; private set; }

    public int UnsureReviewers { get; private set; }

    public bool NeedsSecondLook { get; private set; }

    public DangerDetails? Hole { get; private set; }

    public bool IsSameAs(Guid reporterId, Sighting sighting, IReadOnlyCollection<Guid> files) =>
        ReporterId == reporterId && Sighting == sighting && Files.SequenceEqual(files.Order());

    public bool IsSameHoleAs(Sighting sighting, int withinMetres)
    {
        ArgumentNullException.ThrowIfNull(sighting);
        var (type, height, direction) = Hole is { } hole
            ? (hole.Type, hole.Height, hole.Direction)
            : (Sighting.Type, Sighting.Height, Sighting.Direction);
        var isSameWay = direction is not { } own
            || sighting.Direction is not { } theirs
            || Compass.Difference(own, theirs) <= Compass.QuarterCircle;
        return type == sighting.Type && height == sighting.Height && isSameWay && MetresTo(sighting) <= withinMetres;
    }

    public double MetresTo(Sighting sighting)
    {
        ArgumentNullException.ThrowIfNull(sighting);
        return Spot.MetresTo(new Place(sighting.Latitude, sighting.Longitude));
    }

    public void MeetSameHole(ModelFind? find) =>
        Find = (Find ?? find) is { } known ? known with { Alone = Find is { Alone: true } && find is not null } : null;

    public Result<Unit> TakeAnswer(FindAnswer answer)
    {
        if (State != ReportState.Waiting)
        {
            return new Error(ReviewErrorCodes.DecidedLater, ErrorKind.Conflict);
        }

        Answer = answer;
        return Unit.Value;
    }

    public void Mark(IReadOnlyList<FraudSign> signs) => Signs = signs;

    public void SetSign(FraudSign sign, bool isSeen) =>
        Signs = isSeen ? [.. Signs.Union([sign])] : [.. Signs.Except([sign])];

    public void Doubt(DateTimeOffset? since) =>
        DoubtedAt = State == ReportState.Approved && since is not null ? DoubtedAt ?? since : null;

    public void JoinTo(Report lead)
    {
        ArgumentNullException.ThrowIfNull(lead);
        LeadId = lead.Id;
        State = lead.State;
        lead.Joined++;
        lead.SeenAgainAt = Later(lead.SeenAgainAt, Sighting.SeenAt);
    }

    public void Follow(Report lead)
    {
        ArgumentNullException.ThrowIfNull(lead);
        State = lead.State;
    }

    public void Hold(Guid reviewerId, DateTimeOffset until)
    {
        HolderId = reviewerId;
        HeldUntil = until;
    }

    public Result<Unit> CheckHold(Guid reviewerId, DateTimeOffset now) =>
        HolderId == reviewerId && HeldUntil > now
            ? Unit.Value
            : new Error(ReviewErrorCodes.NotHeld, ErrorKind.Conflict);

    public void LetGo()
    {
        HolderId = null;
        HeldUntil = null;
    }

    public ReviewDecision Decide(Judgement judgement, Guid reviewerId, ReviewPolicy policy, Guid eventId, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(judgement);
        ArgumentNullException.ThrowIfNull(policy);
        var isSecondLook = NeedsSecondLook;
        LetGo();
        Decisions++;

        if (judgement.Kind == ReviewKind.CantTell && !isSecondLook)
        {
            UnsureReviewers++;
        }

        var next = judgement.Kind switch
        {
            ReviewKind.Approve => ReportState.Approved,
            ReviewKind.Reject => ReportState.Rejected,
            _ when isSecondLook => State,
            _ when UnsureReviewers >= policy.UnsureReviewers => ReportState.Unsure,
            _ => ReportState.Waiting,
        };
        NeedsSecondLook = !isSecondLook && policy.SecondLook && next is (ReportState.Approved or ReportState.Rejected);
        MoveTo(next, judgement.Hole, new HoleStep(eventId, now, reviewerId, judgement.Reason));
        return new ReviewDecision(Id, Decisions, judgement, reviewerId, isSecondLook, now);
    }

    public ReviewDecision? Confirm(Judgement judgement, Guid eventId, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(judgement);

        if (State != ReportState.Waiting || Decisions > 0)
        {
            return null;
        }

        LetGo();
        Decisions++;
        MoveTo(ReportState.Approved, judgement.Hole, new HoleStep(eventId, now, null, judgement.Reason));
        return new ReviewDecision(Id, Decisions, judgement, null, isSecondLook: false, now);
    }

    public Result<Unit> Undo(ReviewDecision decision, Guid by, string? reason, Guid eventId, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(decision);

        if (decision.Number != Decisions || decision.UndoneAt is not null)
        {
            return new Error(ReviewErrorCodes.DecidedLater, ErrorKind.Conflict);
        }

        if (decision is { Kind: ReviewKind.CantTell, IsSecondLook: false })
        {
            UnsureReviewers--;
        }

        if (NeedsSecondLook)
        {
            NeedsSecondLook = false;
            LetGo();
        }

        Decisions++;
        decision.Undo(by, now);
        MoveTo(ReportState.Waiting, null, new HoleStep(eventId, now, by, reason));
        return Unit.Value;
    }

    public void ForgetReporter()
    {
        ReporterId = null;
        Sighting = Sighting with { Note = null };
        Files = [];
        Answer = null;
    }

    private DateTimeOffset LastSeenAt => Later(SeenAgainAt, Sighting.SeenAt);

    private static DateTimeOffset Later(DateTimeOffset? first, DateTimeOffset second) => first > second ? first.Value : second;

    private void MoveTo(ReportState next, DangerDetails? hole, HoleStep step)
    {
        var approved = next == ReportState.Approved;

        if (!approved)
        {
            DoubtedAt = null;
        }

        if (approved == (State == ReportState.Approved))
        {
            State = next;
            return;
        }

        State = next;
        Raise(new HoleJudged(
            step.EventId, step.At, Id, Decisions, approved, (approved ? hole : Hole)!, LastSeenAt, step.By, step.Reason));
        Hole = approved ? hole : null;
        Spot = Hole?.Place ?? new Place(Sighting.Latitude, Sighting.Longitude);
    }

    private sealed record HoleStep(Guid EventId, DateTimeOffset At, Guid? By, string? Reason);
}
