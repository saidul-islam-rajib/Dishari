using Platform.Dangers;
using Platform.Domain;

namespace Platform.Evidence.Domain.Training;

public readonly record struct TrainingPictureId(Guid Value) : IEntityId<TrainingPictureId>
{
    public static TrainingPictureId From(Guid value) => new(value);
}

public enum PictureOrigin
{
    Team,
    Rider,
}

public enum TrainingState
{
    Waiting,
    Marked,
    Unusable,
}

public sealed record PictureSource(PictureOrigin Origin, Guid SenderId, Place Place, RoadSide Side, DateTimeOffset TakenAt);

public sealed class TrainingPicture : AggregateRoot<TrainingPictureId>
{
    public TrainingPicture(TrainingPictureId id, PictureSource source, DateTimeOffset now)
        : base(id)
    {
        ArgumentNullException.ThrowIfNull(source);
        Origin = source.Origin;
        SenderId = source.SenderId;
        Latitude = source.Place.Latitude;
        Longitude = source.Place.Longitude;
        Side = source.Side;
        TakenAt = source.TakenAt;
        AddedAt = now;
    }

    private TrainingPicture()
    {
    }

    public PictureOrigin Origin { get; private set; }

    public Guid SenderId { get; private set; }

    public double Latitude { get; private set; }

    public double Longitude { get; private set; }

    public RoadSide Side { get; private set; }

    public DateTimeOffset TakenAt { get; private set; }

    public DateTimeOffset AddedAt { get; private set; }

    public TrainingState State { get; private set; }

    public Marking? Marking { get; private set; }

    public Guid? MarkerId { get; private set; }

    public DateTimeOffset? MarkedAt { get; private set; }

    public Guid? HolderId { get; private set; }

    public DateTimeOffset? HeldUntil { get; private set; }

    public void Hold(Guid markerId, DateTimeOffset until)
    {
        HolderId = markerId;
        HeldUntil = until;
    }

    public void LetGo()
    {
        HolderId = null;
        HeldUntil = null;
    }

    public Result<Unit> CheckHold(Guid markerId, DateTimeOffset now) =>
        HolderId == markerId && HeldUntil > now
            ? Unit.Value
            : new Error(TrainingErrorCodes.NotHeld, ErrorKind.Conflict);

    public void Mark(Marking marking, Guid markerId, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(marking);
        LetGo();
        Marking = marking;
        MarkerId = markerId;
        MarkedAt = now;
        State = marking.Answer == MarkingAnswer.CantTell ? TrainingState.Unusable : TrainingState.Marked;
    }
}
