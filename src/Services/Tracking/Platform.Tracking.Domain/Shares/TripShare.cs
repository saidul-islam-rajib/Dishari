using Platform.Domain;

namespace Platform.Tracking.Domain.Shares;

public readonly record struct TripShareId(Guid Value) : IEntityId<TripShareId>
{
    public static TripShareId From(Guid value) => new(value);
}

public sealed class TripShare : AggregateRoot<TripShareId>
{
    public TripShare(TripShareId id, Guid tripId, Guid accountId, byte[] codeHash, DateTimeOffset createdAt)
        : base(id) => (TripId, AccountId, CodeHash, CreatedAt) = (tripId, accountId, codeHash, createdAt);

    private TripShare()
    {
    }

    public Guid TripId { get; private set; }

    public Guid AccountId { get; private set; }

    public byte[] CodeHash { get; private set; } = [];

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? SeenAt { get; private set; }

    public int Version { get; private set; } = 1;

    public void See(DateTimeOffset now)
    {
        if (SeenAt is null)
        {
            SeenAt = now;
            Version++;
        }
    }
}
