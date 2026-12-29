using Platform.Domain;

namespace Platform.Evidence.Domain.Warnings;

public readonly record struct WrongWarningId(Guid Value) : IEntityId<WrongWarningId>
{
    public static WrongWarningId From(Guid value) => new(value);
}

public sealed record WarningCalledWrong(
    Guid EventId, DateTimeOffset OccurredAt, WrongWarningId WarningId, Guid HoleId, DateTimeOffset WarnedAt)
    : DomainEvent(EventId, OccurredAt);

public sealed class WrongWarning : AggregateRoot<WrongWarningId>
{
    public WrongWarning(WrongWarningId id, Guid riderId, Guid holeId)
        : base(id)
    {
        RiderId = riderId;
        HoleId = holeId;
    }

    private WrongWarning()
    {
    }

    public Guid RiderId { get; private set; }

    public Guid HoleId { get; private set; }

    public DateTimeOffset WarnedAt { get; private set; }

    public DateTimeOffset SentAt { get; private set; }

    public bool Covers(DateTimeOffset warnedAt) => warnedAt <= WarnedAt;

    public void Say(DateTimeOffset warnedAt, Guid eventId, DateTimeOffset now)
    {
        WarnedAt = warnedAt;
        SentAt = now;
        Raise(new WarningCalledWrong(eventId, now, Id, HoleId, warnedAt));
    }
}

public static class WarningErrorCodes
{
    public const string TooMany = "warnings.too_many";
}
