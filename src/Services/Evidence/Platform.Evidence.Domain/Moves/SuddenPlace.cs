using Platform.Dangers;
using Platform.Domain;

namespace Platform.Evidence.Domain.Moves;

public readonly record struct SuddenPlaceId(Guid Value) : IEntityId<SuddenPlaceId>
{
    public static SuddenPlaceId From(Guid value) => new(value);
}

public readonly record struct SuddenMoveId(Guid Value) : IEntityId<SuddenMoveId>
{
    public static SuddenMoveId From(Guid value) => new(value);
}

public enum MoveKind
{
    Braking,
    Swerving,
}

public enum SuddenPlaceState
{
    Gathering,
    Waiting,
    Closed,
}

public sealed record SuddenSpot(double Latitude, double Longitude, int? Direction)
{
    public Place Place => new(Latitude, Longitude);
}

public sealed class SuddenMove : AggregateRoot<SuddenMoveId>
{
    public SuddenMove(SuddenMoveId id, Guid riderId, SuddenPlaceId placeId, MoveKind kind, DateTimeOffset hour, DateTimeOffset now)
        : base(id)
    {
        RiderId = riderId;
        PlaceId = placeId;
        Kind = kind;
        Hour = hour;
        SentAt = now;
    }

    private SuddenMove()
    {
    }

    public Guid RiderId { get; private set; }

    public SuddenPlaceId PlaceId { get; private set; }

    public MoveKind Kind { get; private set; }

    public DateTimeOffset Hour { get; private set; }

    public DateTimeOffset SentAt { get; private set; }
}

public sealed class SuddenPlace : AggregateRoot<SuddenPlaceId>
{
    public SuddenPlace(SuddenPlaceId id, SuddenSpot spot)
        : base(id)
    {
        ArgumentNullException.ThrowIfNull(spot);
        Latitude = spot.Latitude;
        Longitude = spot.Longitude;
        Direction = spot.Direction;
    }

    private SuddenPlace()
    {
    }

    public double Latitude { get; private set; }

    public double Longitude { get; private set; }

    public int? Direction { get; private set; }

    public SuddenPlaceState State { get; private set; }

    public int Riders { get; private set; }

    public int Brakes { get; private set; }

    public int Swerves { get; private set; }

    public DateTimeOffset LastHour { get; private set; }

    public DateTimeOffset LastSentAt { get; private set; }

    public DateTimeOffset? ClosedAt { get; private set; }

    public Place Spot => new(Latitude, Longitude);

    public bool IsSameAs(SuddenSpot spot, int withinMetres)
    {
        ArgumentNullException.ThrowIfNull(spot);
        var isSameWay = Direction is not { } own
            || spot.Direction is not { } theirs
            || Compass.Difference(own, theirs) <= Compass.QuarterCircle;
        return isSameWay && Spot.MetresTo(spot.Place) <= withinMetres;
    }

    public void Take(SuddenMove move, int riders, int ridersNeeded)
    {
        ArgumentNullException.ThrowIfNull(move);
        Riders = riders;
        Brakes += move.Kind == MoveKind.Braking ? 1 : 0;
        Swerves += move.Kind == MoveKind.Swerving ? 1 : 0;
        LastHour = move.Hour > LastHour ? move.Hour : LastHour;
        LastSentAt = move.SentAt;

        if (State == SuddenPlaceState.Gathering && riders >= ridersNeeded)
        {
            State = SuddenPlaceState.Waiting;
        }
    }

    public Result<Unit> Close(DateTimeOffset now)
    {
        if (State != SuddenPlaceState.Waiting)
        {
            return new Error(MoveErrorCodes.NotWaiting, ErrorKind.Conflict, "id");
        }

        State = SuddenPlaceState.Closed;
        ClosedAt = now;
        return Unit.Value;
    }
}

public static class MoveErrorCodes
{
    public const string TooMany = "moves.too_many";
    public const string UnknownPlace = "moves.unknown_place";
    public const string NotWaiting = "moves.not_waiting";
}
