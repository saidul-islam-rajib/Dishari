using Platform.Domain;

namespace Platform.Tracking.Domain.Meetings;

public readonly record struct MeetingId(Guid Value) : IEntityId<MeetingId>
{
    public static MeetingId From(Guid value) => new(value);
}

public enum MeetingState
{
    Searching,
    Coming,
    Riding,
    Ended,
}

public enum MeetingSide
{
    Customer,
    Rider,
}

public sealed class Meeting : AggregateRoot<MeetingId>
{
    public Meeting(MeetingId id, Guid customerId)
        : base(id) => CustomerId = customerId;

    private Meeting()
    {
    }

    public Guid CustomerId { get; private set; }

    public Guid? RiderId { get; private set; }

    public MeetingState State { get; private set; }

    public DateTimeOffset LastNewsAt { get; private set; }

    public int Version { get; private set; } = 1;

    public bool Accept(Guid riderId, DateTimeOffset at) => Learn(at, () => (RiderId, State) = (riderId, MeetingState.Coming));

    public bool LoseRider(Guid riderId, DateTimeOffset at) =>
        (RiderId is null || RiderId == riderId) && Learn(at, () => (RiderId, State) = (null, MeetingState.Searching));

    public bool Start(Guid riderId, DateTimeOffset at) => Learn(at, () => (RiderId, State) = (riderId, MeetingState.Riding));

    public bool End(DateTimeOffset at) => Learn(at, () => State = MeetingState.Ended);

    public MeetingSide? SideOf(Guid accountId)
    {
        if (State == MeetingState.Ended)
        {
            return null;
        }

        return accountId == CustomerId ? MeetingSide.Customer : accountId == RiderId ? MeetingSide.Rider : null;
    }

    public bool Shows(MeetingSide side) =>
        State == MeetingState.Coming || (State == MeetingState.Riding && side == MeetingSide.Rider);

    private bool Learn(DateTimeOffset at, Action change)
    {
        if (State == MeetingState.Ended || at < LastNewsAt)
        {
            return false;
        }

        change();
        LastNewsAt = at;
        Version++;
        return true;
    }
}
