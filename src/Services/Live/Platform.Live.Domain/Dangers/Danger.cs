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
}

public sealed record DangerFacts
{
    public required DangerDetails Details { get; init; }

    public DangerState State { get; init; }

    public DangerConfirmation Confirmation { get; init; }

    public required DateTimeOffset ConfirmedAt { get; init; }

    public DateTimeOffset? EndsAt { get; init; }
}

public sealed record DangerStamp(Guid Operation, DateTimeOffset At, Guid By, string? Reason);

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

    public long Order { get; private set; }

    public DateTimeOffset AddedAt { get; private set; }

    public Guid AddedBy { get; private set; }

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

    public Result<Unit> Change(DangerDetails details, DangerType type, DangerStamp stamp)
    {
        ArgumentNullException.ThrowIfNull(details);
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(stamp);

        if (State != DangerState.Active)
        {
            return new Error(DangerErrorCodes.Closed, ErrorKind.Conflict);
        }

        if (details == Facts.Details)
        {
            return new Error(DangerErrorCodes.Unchanged, ErrorKind.Conflict);
        }

        var facts = Facts with { Details = details };
        Apply(
            details.Type == Type ? facts : facts with { EndsAt = type.EndOf(stamp.At) },
            DangerChangeKind.Changed,
            stamp);
        return Unit.Value;
    }

    public bool HasEnded(DateTimeOffset now) => Facts.EndsAt <= now;

    public bool Warns(DangerType type, int seriousDepthCm, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(type);
        return State == DangerState.Active
            && type.On
            && !HasEnded(now)
            && Facts.Details.LevelFor(seriousDepthCm) == DangerLevel.Serious;
    }

    private void Apply(DangerFacts facts, DangerChangeKind kind, DangerStamp stamp)
    {
        Facts = facts;
        Type = facts.Details.Type;
        Latitude = facts.Details.Place.Latitude;
        Longitude = facts.Details.Place.Longitude;
        State = facts.State;
        ChangedAt = stamp.At;
        Version++;
        Raise(new DangerChanged(Id, Version, kind, facts, stamp));
    }
}
