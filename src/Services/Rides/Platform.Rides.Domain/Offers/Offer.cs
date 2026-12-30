using Platform.Domain;
using Platform.Rides.Domain.Trips;

namespace Platform.Rides.Domain.Offers;

public readonly record struct OfferId(Guid Value) : IEntityId<OfferId>
{
    public static OfferId From(Guid value) => new(value);
}

public enum OfferState
{
    Waiting,
    Accepted,
    Refused,
    Silent,
    Withdrawn,
}

public sealed record OfferWay(int Metres, int Seconds);

public sealed class Offer : AggregateRoot<OfferId>
{
    public Offer(OfferId id, TripId tripId, Guid riderId, OfferWay way, DateTimeOffset sentAt, DateTimeOffset endsAt)
        : base(id) => (TripId, RiderId, Metres, Seconds, SentAt, EndsAt) = (tripId, riderId, way.Metres, way.Seconds, sentAt, endsAt);

    private Offer()
    {
    }

    public TripId TripId { get; private set; }

    public Guid RiderId { get; private set; }

    public int Metres { get; private set; }

    public int Seconds { get; private set; }

    public DateTimeOffset SentAt { get; private set; }

    public DateTimeOffset EndsAt { get; private set; }

    public OfferState State { get; private set; } = OfferState.Waiting;

    public bool IsWaitingAt(DateTimeOffset now) => State == OfferState.Waiting && now < EndsAt;

    public void Close(OfferState state) => State = State == OfferState.Waiting ? state : State;
}

public static class OfferErrorCodes
{
    public const string Gone = "offers.gone";
}
