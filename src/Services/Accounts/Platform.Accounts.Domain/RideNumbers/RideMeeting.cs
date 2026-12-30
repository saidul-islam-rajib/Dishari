using Platform.Domain;

namespace Platform.Accounts.Domain.RideNumbers;

public readonly record struct RideMeetingId(Guid Value) : IEntityId<RideMeetingId>
{
    public static RideMeetingId From(Guid value) => new(value);
}

public static class RideNumberErrorCodes
{
    public const string Hidden = "ride_numbers.hidden";
    public const string NoNumber = "ride_numbers.no_number";
}

public sealed class RideMeeting : AggregateRoot<RideMeetingId>
{
    public RideMeeting(RideMeetingId id, Guid tripId, Guid customerId, Guid riderId, DateTimeOffset now)
        : base(id) => (TripId, CustomerId, RiderId, ChangedAt) = (tripId, customerId, riderId, now);

    private RideMeeting()
    {
    }

    public Guid TripId { get; private set; }

    public Guid CustomerId { get; private set; }

    public Guid RiderId { get; private set; }

    public DateTimeOffset? BeganAt { get; private set; }

    public DateTimeOffset? EndedAt { get; private set; }

    public DateTimeOffset ChangedAt { get; private set; }

    public void Begin(DateTimeOffset at, DateTimeOffset now) => (BeganAt, ChangedAt) = (BeganAt > at ? BeganAt : at, now);

    public void End(DateTimeOffset at, DateTimeOffset now) => (EndedAt, ChangedAt) = (EndedAt > at ? EndedAt : at, now);

    public bool IsRunning() => BeganAt is { } began && !(EndedAt >= began);
}
