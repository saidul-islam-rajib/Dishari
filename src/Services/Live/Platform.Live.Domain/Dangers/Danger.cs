using Platform.Dangers;
using Platform.Domain;
using Platform.Live.Domain.DangerTypes;

namespace Platform.Live.Domain.Dangers;

public readonly record struct DangerId(Guid Value) : IEntityId<DangerId>
{
    public static DangerId From(Guid value) => new(value);
}

public enum DangerState
{
    Active,
    Repaired,
    Merged,
    Removed,
}

public enum DangerConfirmation
{
    NotVisited,
    Visited,
    RiderConfirmed,
    ApprovedFromEvidence,
}

public enum DangerChangeKind
{
    Added,
    Changed,
    Merged,
    Split,
    Undone,
    Repaired,
    Filled,
    WashedOut,
    Confirmed,
    Visited,
}

public sealed record DangerFacts
{
    public required DangerDetails Details { get; init; }

    public DangerState State { get; init; }

    public DangerConfirmation Confirmation { get; init; }

    public required DateTimeOffset ConfirmedAt { get; init; }

    public DateTimeOffset? EndsAt { get; init; }

    public Guid? MergedInto { get; init; }

    public bool Filled { get; init; }
}

public sealed record DangerStamp(Guid Operation, DateTimeOffset At, Guid? By, string? Reason);

public sealed record DangerChanged(
    DangerId DangerId,
    int Version,
    DangerChangeKind Kind,
    DangerFacts Facts,
    DangerStamp Stamp) : DomainEvent(Stamp.Operation, Stamp.At);

public sealed class Danger : AggregateRoot<DangerId>
{
    private Danger(DangerId id, DangerStamp stamp)
        : base(id)
    {
        AddedAt = stamp.At;
        AddedBy = stamp.By;
    }

    private Danger()
    {
    }

    public DangerFacts Facts { get; private set; } = null!;

    public string Type { get; private set; } = string.Empty;

    public double Latitude { get; private set; }

    public double Longitude { get; private set; }

    public DangerState State { get; private set; }

    public bool Filled { get; private set; }

    public DateTimeOffset ConfirmedAt { get; private set; }

    public DateTimeOffset? EndsAt { get; private set; }

    public long Order { get; private set; }

    public DateTimeOffset AddedAt { get; private set; }

    public Guid? AddedBy { get; private set; }

    public DateTimeOffset ChangedAt { get; private set; }

    public int Version { get; private set; }

    public static Danger Add(DangerId id, DangerDetails details, DangerType type, DangerStamp stamp)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(stamp);
        var danger = new Danger(id, stamp);
        danger.Apply(
            new DangerFacts { Details = details, ConfirmedAt = stamp.At, EndsAt = type.EndOf(stamp.At) },
            DangerChangeKind.Added,
            stamp);
        return danger;
    }

    public static Danger Approve(DangerId id, DangerDetails details, DangerType type, DateTimeOffset seenAt, DangerStamp stamp)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(stamp);
        var danger = new Danger(id, stamp);
        danger.Apply(ApprovedFacts(details, type, seenAt, stamp), DangerChangeKind.Added, stamp);
        return danger;
    }

    public void ApproveAgain(DangerDetails details, DangerType type, DateTimeOffset seenAt, DangerStamp stamp)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(stamp);

        if (State == DangerState.Removed)
        {
            Apply(ApprovedFacts(details, type, seenAt, stamp), DangerChangeKind.Added, stamp);
        }
    }

    public void Withdraw(DangerStamp stamp)
    {
        if (State == DangerState.Active)
        {
            Restore(null, stamp);
        }
    }

    public Result<Unit> Change(DangerDetails details, DangerType type, DangerStamp stamp)
    {
        ArgumentNullException.ThrowIfNull(details);
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(stamp);

        return State == DangerState.Active && details == Facts.Details
            ? new Error(DangerErrorCodes.Unchanged, ErrorKind.Conflict)
            : ApplyWhileActive(FactsWith(details, type, stamp), DangerChangeKind.Changed, stamp);
    }

    public Result<Unit> Repair(DangerTypeDefinition definition, DangerStamp stamp)
    {
        ArgumentNullException.ThrowIfNull(definition);

        return definition.ClosedByVisit
            ? new Error(DangerErrorCodes.VisitNeeded, ErrorKind.Conflict)
            : ApplyWhileActive(Facts with { State = DangerState.Repaired }, DangerChangeKind.Repaired, stamp);
    }

    public Result<Unit> Fill(bool filled, DangerTypeDefinition definition, DangerStamp stamp)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(stamp);

        if (!definition.Sized)
        {
            return new Error(DangerErrorCodes.CantBeFilled, ErrorKind.Conflict);
        }

        return filled == Filled
            ? new Error(DangerErrorCodes.Unchanged, ErrorKind.Conflict)
            : ApplyWhileActive(
                Facts with { Filled = filled, ConfirmedAt = stamp.At },
                filled ? DangerChangeKind.Filled : DangerChangeKind.WashedOut,
                stamp);
    }

    public Result<Unit> Confirm(DangerType type, DangerStamp stamp)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(stamp);
        return ApplyWhileActive(
            Facts with { ConfirmedAt = stamp.At, EndsAt = type.EndOf(stamp.At) }, DangerChangeKind.Confirmed, stamp);
    }

    public void Visit(bool repaired, DangerType type, DateTimeOffset seenAt, DangerStamp stamp)
    {
        ArgumentNullException.ThrowIfNull(type);

        if (State != DangerState.Active || (seenAt <= ConfirmedAt && (repaired || Facts.Confirmation == DangerConfirmation.Visited)))
        {
            return;
        }

        var facts = Facts with { Confirmation = DangerConfirmation.Visited };

        if (repaired)
        {
            Apply(facts with { State = DangerState.Repaired }, DangerChangeKind.Repaired, stamp);
            return;
        }

        var confirmedAt = seenAt > ConfirmedAt ? seenAt : ConfirmedAt;
        Apply(facts with { ConfirmedAt = confirmedAt, EndsAt = type.EndOf(confirmedAt) }, DangerChangeKind.Visited, stamp);
    }

    public DateTimeOffset? RecheckAt(DangerType type, int fillingRecheckHours)
    {
        ArgumentNullException.ThrowIfNull(type);

        if (State != DangerState.Active)
        {
            return null;
        }

        int? hours = Filled
            ? Math.Min(fillingRecheckHours, type.RecheckAfterHours ?? fillingRecheckHours)
            : type.RecheckAfterHours;
        return hours is null ? null : ConfirmedAt.AddHours(hours.Value);
    }

    public Danger SplitOff(DangerId id, DangerDetails details, DangerType type, DangerStamp stamp)
    {
        ArgumentNullException.ThrowIfNull(details);
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(stamp);
        var part = new Danger(id, stamp);
        part.Apply(FactsWith(details, type, stamp), DangerChangeKind.Split, stamp);
        return part;
    }

    public Result<Unit> KeepPart(DangerDetails details, DangerType type, DangerStamp stamp)
    {
        ArgumentNullException.ThrowIfNull(details);
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(stamp);
        return ApplyWhileActive(FactsWith(details, type, stamp), DangerChangeKind.Split, stamp);
    }

    public Result<Unit> Absorb(IReadOnlyList<Danger> others, DangerStamp stamp)
    {
        ArgumentNullException.ThrowIfNull(others);
        ArgumentNullException.ThrowIfNull(stamp);

        if (others.Prepend(this).Any(danger => danger.State != DangerState.Active))
        {
            return new Error(DangerErrorCodes.Closed, ErrorKind.Conflict);
        }

        foreach (var other in others)
        {
            other.Apply(
                other.Facts with { State = DangerState.Merged, MergedInto = Id.Value }, DangerChangeKind.Merged, stamp);
        }

        Apply(
            Facts with { Details = others.Aggregate(Facts.Details, (details, other) => details.With(other.Facts.Details)) },
            DangerChangeKind.Merged,
            stamp);
        return Unit.Value;
    }

    public void Restore(DangerFacts? before, DangerStamp stamp)
    {
        ArgumentNullException.ThrowIfNull(stamp);
        Apply(before ?? Facts with { State = DangerState.Removed }, DangerChangeKind.Undone, stamp);
    }

    public bool HasEnded(DateTimeOffset now) => EndsAt <= now;

    public bool Warns(DangerType type, int seriousDepthCm, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(type);
        return State == DangerState.Active
            && type.On
            && !HasEnded(now)
            && Facts.Details.LevelFor(seriousDepthCm) == DangerLevel.Serious;
    }

    private static DangerFacts ApprovedFacts(DangerDetails details, DangerType type, DateTimeOffset seenAt, DangerStamp stamp) => new()
    {
        Details = details,
        Confirmation = stamp.By is null ? DangerConfirmation.RiderConfirmed : DangerConfirmation.ApprovedFromEvidence,
        ConfirmedAt = seenAt,
        EndsAt = type.EndOf(seenAt),
    };

    private DangerFacts FactsWith(DangerDetails details, DangerType type, DangerStamp stamp) => Facts with
    {
        Details = details,
        EndsAt = details.Type == Type ? Facts.EndsAt : type.EndOf(stamp.At),
    };

    private Result<Unit> ApplyWhileActive(DangerFacts facts, DangerChangeKind kind, DangerStamp stamp)
    {
        if (State != DangerState.Active)
        {
            return new Error(DangerErrorCodes.Closed, ErrorKind.Conflict);
        }

        Apply(facts, kind, stamp);
        return Unit.Value;
    }

    private void Apply(DangerFacts facts, DangerChangeKind kind, DangerStamp stamp)
    {
        Facts = facts;
        Type = facts.Details.Type;
        Latitude = facts.Details.Place.Latitude;
        Longitude = facts.Details.Place.Longitude;
        State = facts.State;
        Filled = facts.Filled;
        ConfirmedAt = facts.ConfirmedAt;
        EndsAt = facts.EndsAt;
        ChangedAt = stamp.At;
        Version++;
        Raise(new DangerChanged(Id, Version, kind, facts, stamp));
    }
}
