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
    SecondLook,
    Disputed,
    Marked,
    Unusable,
}

public sealed record PictureSource(PictureOrigin Origin, Guid SenderId, Place Place, RoadSide Side, DateTimeOffset TakenAt);

public sealed record MarkingPolicy(bool SecondLook, Agreement Agreement);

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

    public Marking? SecondMarking { get; private set; }

    public Guid? SecondMarkerId { get; private set; }

    public Guid? SettledBy { get; private set; }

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

    public bool HasMarks(Marking marking, Guid markerId)
    {
        ArgumentNullException.ThrowIfNull(marking);
        return (MarkerId == markerId && marking.IsSameAs(Marking))
            || (SecondMarkerId == markerId && marking.IsSameAs(SecondMarking));
    }

    public void Mark(Marking marking, Guid markerId, MarkingPolicy policy, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(marking);
        ArgumentNullException.ThrowIfNull(policy);
        LetGo();
        MarkedAt = now;

        if (Marking is null)
        {
            Marking = marking;
            MarkerId = markerId;
            State = policy.SecondLook ? TrainingState.SecondLook : Finish(marking);
            return;
        }

        SecondMarking = marking;
        SecondMarkerId = markerId;
        State = policy.Agreement.Holds(Marking, marking) ? Finish(Marking) : TrainingState.Disputed;
    }

    public Result<Unit> Settle(Marking marking, Guid by, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(marking);

        if (State != TrainingState.Disputed)
        {
            return new Error(TrainingErrorCodes.NotDisputed, ErrorKind.Conflict);
        }

        Marking = marking;
        SettledBy = by;
        MarkedAt = now;
        State = Finish(marking);
        return Unit.Value;
    }

    private static TrainingState Finish(Marking marking) =>
        marking.Answer == MarkingAnswer.CantTell ? TrainingState.Unusable : TrainingState.Marked;
}
