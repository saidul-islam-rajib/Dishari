using Platform.Dangers;
using Platform.Domain;

namespace Platform.Evidence.Domain.Reports;

public enum ReviewKind
{
    Approve,
    Reject,
    CantTell,
}

public sealed record Judgement(ReviewKind Kind, DangerDetails? Hole, string? Reason);

public sealed record HoleJudged(
    Guid EventId, DateTimeOffset OccurredAt, ReportId ReportId, int Number, bool Approved, DangerDetails Hole, DateTimeOffset SeenAt, Guid? By, string? Reason)
    : DomainEvent(EventId, OccurredAt);

public sealed class ReviewDecision
{
    internal ReviewDecision(ReportId reportId, int number, Judgement judgement, Guid? reviewerId, bool isSecondLook, DateTimeOffset now)
    {
        IsSecondLook = isSecondLook;
        ReportId = reportId;
        Number = number;
        Kind = judgement.Kind;
        Hole = judgement.Hole;
        Reason = judgement.Reason;
        ReviewerId = reviewerId;
        DecidedAt = now;
    }

    private ReviewDecision()
    {
    }

    public ReportId ReportId { get; private set; }

    public int Number { get; private set; }

    public ReviewKind Kind { get; private set; }

    public DangerDetails? Hole { get; private set; }

    public string? Reason { get; private set; }

    public Guid? ReviewerId { get; private set; }

    public bool IsSecondLook { get; private set; }

    public DateTimeOffset DecidedAt { get; private set; }

    public DateTimeOffset? UndoneAt { get; private set; }

    public Guid? UndoneBy { get; private set; }

    public bool IsSameAs(Judgement judgement, Guid reviewerId)
    {
        ArgumentNullException.ThrowIfNull(judgement);
        return UndoneAt is null && ReviewerId == reviewerId && Kind == judgement.Kind && Hole == judgement.Hole;
    }

    internal void Undo(Guid by, DateTimeOffset now)
    {
        UndoneAt = now;
        UndoneBy = by;
    }
}
