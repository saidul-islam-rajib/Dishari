using Platform.Domain;

namespace Platform.Rides.Domain.Offers;

public readonly record struct AvoidanceId(Guid Value) : IEntityId<AvoidanceId>
{
    public static AvoidanceId From(Guid value) => new(value);
}

public sealed class Avoidance : AggregateRoot<AvoidanceId>
{
    public Avoidance(AvoidanceId id, Guid accountId, Guid otherId, DateTimeOffset at)
        : base(id) => (AccountId, OtherId, At) = (accountId, otherId, at);

    private Avoidance()
    {
    }

    public Guid AccountId { get; private set; }

    public Guid OtherId { get; private set; }

    public DateTimeOffset At { get; private set; }
}
