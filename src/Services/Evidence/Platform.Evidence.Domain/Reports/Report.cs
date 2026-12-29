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

    public ReviewDecision Decide(Judgement judgement, Guid reviewerId, int unsureReviewers, Guid eventId, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(judgement);

        if (judgement.Kind == ReviewKind.CantTell)
        {
            UnsureReviewers++;
        }

        State = judgement.Kind switch
        {
            ReviewKind.Approve => ReportState.Approved,
            ReviewKind.Reject => ReportState.Rejected,
            _ when UnsureReviewers >= unsureReviewers => ReportState.Unsure,
            _ => ReportState.Waiting,
        };
        LetGo();
        Decisions++;
        Announce(judgement.Hole, approved: true, reviewerId, judgement.Reason, eventId, now);
        return new ReviewDecision(Id, Decisions, judgement, reviewerId, now);
    }

    public Result<Unit> Undo(ReviewDecision decision, Guid by, string? reason, Guid eventId, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(decision);

        if (decision.Number != Decisions || decision.UndoneAt is not null)
        {
            return new Error(ReviewErrorCodes.DecidedLater, ErrorKind.Conflict);
        }

        if (decision.Kind == ReviewKind.CantTell)
        {
            UnsureReviewers--;
        }

        State = ReportState.Waiting;
        Decisions++;
        decision.Undo(by, now);
        Announce(decision.Hole, approved: false, by, reason, eventId, now);
        return Unit.Value;
    }

    public void ForgetReporter()
    {
        ReporterId = null;
        Sighting = Sighting with { Note = null };
        Files = [];
    }

    private void Announce(DangerDetails? hole, bool approved, Guid by, string? reason, Guid eventId, DateTimeOffset now)
    {
        if (hole is not null)
        {
            Raise(new HoleJudged(eventId, now, Id, Decisions, approved, hole, Sighting.SeenAt, by, reason));
        }
    }
}
