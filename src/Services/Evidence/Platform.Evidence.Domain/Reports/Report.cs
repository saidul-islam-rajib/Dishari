using Platform.Dangers;
using Platform.Domain;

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

public sealed record Sighting
{
    public required string Type { get; init; }

    public required double Latitude { get; init; }

    public required double Longitude { get; init; }

    public double? AccuracyMetres { get; init; }

    public int? Direction { get; init; }

    public RoadHeight Height { get; init; }

    public string? Note { get; init; }

    public required DateTimeOffset SeenAt { get; init; }
}

public sealed record ReviewPolicy(int UnsureReviewers, bool SecondLook);

public sealed class Report : AggregateRoot<ReportId>
{
    public Report(ReportId id, Guid reporterId, Sighting sighting, IReadOnlyCollection<Guid> files, DateTimeOffset now)
        : base(id)
    {
        ArgumentNullException.ThrowIfNull(files);
        ReporterId = reporterId;
        Sighting = sighting;
        Files = [.. files.Order()];
        SentAt = now;
    }

    private Report()
    {
    }

    public Guid? ReporterId { get; private set; }

    public Sighting Sighting { get; private set; } = null!;

    public IReadOnlyList<Guid> Files { get; private set; } = [];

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
    }

    private void MoveTo(ReportState next, DangerDetails? hole, HoleStep step)
    {
        var approved = next == ReportState.Approved;

        if (approved == (State == ReportState.Approved))
        {
            State = next;
            return;
        }

        State = next;
        Raise(new HoleJudged(
            step.EventId, step.At, Id, Decisions, approved, (approved ? hole : Hole)!, Sighting.SeenAt, step.By, step.Reason));
        Hole = approved ? hole : null;
    }

    private sealed record HoleStep(Guid EventId, DateTimeOffset At, Guid By, string? Reason);
}
