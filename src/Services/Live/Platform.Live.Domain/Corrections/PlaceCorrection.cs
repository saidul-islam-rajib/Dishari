using Platform.Dangers;
using Platform.Domain;

namespace Platform.Live.Domain.Corrections;

public readonly record struct PlaceCorrectionId(Guid Value) : IEntityId<PlaceCorrectionId>
{
    public static PlaceCorrectionId From(Guid value) => new(value);
}

public static class CorrectionErrorCodes
{
    public const string Unknown = "corrections.unknown";
    public const string TooMany = "corrections.too_many";
    public const string TooFar = "corrections.too_far";
    public const string Unchanged = "corrections.unchanged";
    public const string Decided = "corrections.decided";
    public const string Outdated = "corrections.outdated";
}

public enum CorrectedThing
{
    Danger,
    Landmark,
    NewLandmark,
}

public enum CorrectionState
{
    Waiting,
    Approved,
    Refused,
}

public sealed record CorrectedPlace
{
    public required CorrectedThing Thing { get; init; }

    public Guid? SubjectId { get; init; }

    public string? Name { get; init; }

    public required Place Place { get; init; }

    public bool OtherSide { get; init; }

    public string? Note { get; init; }
}

public sealed class PlaceCorrection : AggregateRoot<PlaceCorrectionId>
{
    public PlaceCorrection(PlaceCorrectionId id, Guid accountId, CorrectedPlace corrected, DateTimeOffset now)
        : base(id)
    {
        ArgumentNullException.ThrowIfNull(corrected);
        AccountId = accountId;
        Thing = corrected.Thing;
        SubjectId = corrected.SubjectId;
        Name = corrected.Name;
        Latitude = corrected.Place.Latitude;
        Longitude = corrected.Place.Longitude;
        OtherSide = corrected.OtherSide;
        Note = corrected.Note;
        SentAt = now;
    }

    private PlaceCorrection()
    {
    }

    public Guid? AccountId { get; private set; }

    public CorrectedThing Thing { get; private set; }

    public Guid? SubjectId { get; private set; }

    public string? Name { get; private set; }

    public double Latitude { get; private set; }

    public double Longitude { get; private set; }

    public bool OtherSide { get; private set; }

    public string? Note { get; private set; }

    public DateTimeOffset SentAt { get; private set; }

    public CorrectionState State { get; private set; }

    public Guid? DecidedBy { get; private set; }

    public DateTimeOffset? DecidedAt { get; private set; }

    public Place Position => new(Latitude, Longitude);

    public Result<Unit> Decide(bool isRight, Guid by, DateTimeOffset now)
    {
        if (State != CorrectionState.Waiting)
        {
            return new Error(CorrectionErrorCodes.Decided, ErrorKind.Conflict, "id");
        }

        State = isRight ? CorrectionState.Approved : CorrectionState.Refused;
        DecidedBy = by;
        DecidedAt = now;
        AccountId = null;
        Note = null;
        return Unit.Value;
    }
}
