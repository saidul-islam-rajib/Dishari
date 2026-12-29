using Platform.Domain;
using Platform.Live.Domain.DangerTypes;
using Platform.Live.Domain.Roads;

namespace Platform.Live.Domain.Dangers;

public sealed record HoleMapLimits
{
    public required IReadOnlyList<Place> Area { get; init; }

    public required int MaximumDepthCm { get; init; }

    public required int MaximumWidthCm { get; init; }

    public required int MaximumLengthCm { get; init; }

    public required int MaximumNoteLength { get; init; }

    public required int MergeWithinMetres { get; init; }

    public required int MaximumTogether { get; init; }

    public required int CoveredWithinMetres { get; init; }

    public required double CellDegrees { get; init; }

    public required int MaximumCells { get; init; }

    public required RoadLimits Roads { get; init; }
}

public sealed class DangerRules(HoleMapLimits limits)
{
    private readonly Area _area = new(limits.Area);

    public HoleMapLimits Limits => limits;

    public Area Area => _area;

    public Result<Unit> Check(DangerDetails details, DangerTypeDefinition type)
    {
        ArgumentNullException.ThrowIfNull(details);
        ArgumentNullException.ThrowIfNull(type);
        Error[] errors =
        [
            .. CheckPlace(details.Place),
            .. CheckType(details, type),
            .. CheckSize(details.Size),
            .. CheckNote(details.Note),
        ];

        return errors.Length > 0 ? Result.Failure<Unit>(errors) : Unit.Value;
    }

    public static Result<Unit> CheckTypeChange(DangerTypeDefinition before, DangerDetails after)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);
        return before.ClosedByVisit && after.Type != before.Key
            ? new Error(DangerErrorCodes.VisitNeeded, ErrorKind.Conflict, "type")
            : Unit.Value;
    }

    public Result<Unit> CheckMerge(Danger kept, IReadOnlyList<Danger> others)
    {
        ArgumentNullException.ThrowIfNull(kept);
        ArgumentNullException.ThrowIfNull(others);
        var details = kept.Facts.Details;

        foreach (var other in others.Select(other => other.Facts.Details))
        {
            if (other.Type != details.Type)
            {
                return new Error(DangerErrorCodes.DifferentTypes, ErrorKind.Conflict);
            }

            if (other.Road != details.Road || other.Height != details.Height)
            {
                return new Error(DangerErrorCodes.DifferentRoads, ErrorKind.Conflict);
            }

            if (!details.CoversDirectionOf(other))
            {
                return new Error(DangerErrorCodes.DifferentDirections, ErrorKind.Conflict);
            }

            if (details.Place.MetresTo(other.Place) > limits.MergeWithinMetres)
            {
                return new Error(
                    DangerErrorCodes.TooFarApart,
                    ErrorKind.Conflict,
                    details: new Dictionary<string, object> { ["metres"] = limits.MergeWithinMetres });
            }
        }

        return Unit.Value;
    }

    private static IEnumerable<Error> CheckType(DangerDetails details, DangerTypeDefinition type)
    {
        if (!type.Placed)
        {
            yield return new Error(DangerErrorCodes.NotPlaced, ErrorKind.Invalid, "type");
        }

        if (details.Direction is < 0 or >= Compass.FullCircle)
        {
            yield return new Error(DangerErrorCodes.WrongDirection, ErrorKind.Invalid, "direction");
        }

        if (type.Sized != details.Size is not null)
        {
            yield return new Error(
                type.Sized ? DangerErrorCodes.SizeNeeded : DangerErrorCodes.NoSize, ErrorKind.Invalid, "size");
        }

        if (!type.Sized && details.ChosenLevel is not null)
        {
            yield return new Error(DangerErrorCodes.NoLevel, ErrorKind.Invalid, "chosenLevel");
        }

        if (details is { Size.TellsLevel: false, ChosenLevel: null })
        {
            yield return new Error(DangerErrorCodes.LevelNeeded, ErrorKind.Invalid, "chosenLevel");
        }
    }

    private static IEnumerable<Error> CheckLength(int? value, int maximum, string field)
    {
        if (value is not null && (value <= 0 || value > maximum))
        {
            yield return new Error(
                DangerErrorCodes.WrongSize, ErrorKind.Invalid, field, new Dictionary<string, object> { ["maximum"] = maximum });
        }
    }

    private IEnumerable<Error> CheckPlace(Place place)
    {
        if (!place.IsReal)
        {
            yield return new Error(DangerErrorCodes.WrongPlace, ErrorKind.Invalid, "place");
        }
        else if (!_area.Holds(place))
        {
            yield return new Error(DangerErrorCodes.OutsideArea, ErrorKind.Invalid, "place");
        }
    }

    private IEnumerable<Error> CheckSize(DangerSize? size) => size is null
        ? []
        :
        [
            .. CheckLength(size.DepthCm, limits.MaximumDepthCm, "depthCm"),
            .. CheckLength(size.WidthCm, limits.MaximumWidthCm, "widthCm"),
            .. CheckLength(size.LengthCm, limits.MaximumLengthCm, "lengthCm"),
        ];

    private IEnumerable<Error> CheckNote(string? note)
    {
        if (note?.Length > limits.MaximumNoteLength)
        {
            yield return new Error(
                DangerErrorCodes.NoteTooLong,
                ErrorKind.Invalid,
                "note",
                new Dictionary<string, object> { ["maximum"] = limits.MaximumNoteLength });
        }
    }
}
