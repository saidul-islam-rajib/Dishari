using Platform.Domain;

namespace Platform.Dangers;

public record DangerLimits
{
    public required IReadOnlyList<Place> Area { get; init; }

    public required int MaximumDepthCm { get; init; }

    public required int MaximumWidthCm { get; init; }

    public required int MaximumLengthCm { get; init; }

    public required int MaximumNoteLength { get; init; }
}

public sealed class DangerChecks(DangerLimits limits)
{
    public Area Area { get; } = new(limits.Area);

    public Result<Unit> Check(DangerDetails details, DangerTypeDefinition type)
    {
        ArgumentNullException.ThrowIfNull(details);
        ArgumentNullException.ThrowIfNull(type);
        Error[] errors =
        [
            .. FindPlaceFaults(details.Place),
            .. CheckPosition(details.Direction, type),
            .. CheckLane(details),
            .. CheckType(details, type),
            .. CheckSize(details.Size),
            .. CheckNote(details.Note),
        ];

        return errors.Length > 0 ? Result.Failure<Unit>(errors) : Unit.Value;
    }

    public Result<Unit> CheckSeen(Place place, int? direction, string? note, DangerTypeDefinition type)
    {
        ArgumentNullException.ThrowIfNull(place);
        ArgumentNullException.ThrowIfNull(type);
        Error[] errors = [.. FindPlaceFaults(place), .. CheckPosition(direction, type), .. CheckNote(note)];
        return errors.Length > 0 ? Result.Failure<Unit>(errors) : Unit.Value;
    }

    public Result<Unit> CheckPlace(Place place)
    {
        ArgumentNullException.ThrowIfNull(place);
        Error[] errors = [.. FindPlaceFaults(place)];
        return errors.Length > 0 ? Result.Failure<Unit>(errors) : Unit.Value;
    }

    private static IEnumerable<Error> CheckPosition(int? direction, DangerTypeDefinition type)
    {
        if (!type.Placed)
        {
            yield return new Error(DangerErrorCodes.NotPlaced, ErrorKind.Invalid, "type");
        }

        if (direction is < 0 or >= Compass.FullCircle)
        {
            yield return new Error(DangerErrorCodes.WrongDirection, ErrorKind.Invalid, "direction");
        }
    }

    private static IEnumerable<Error> CheckLane(DangerDetails details)
    {
        if (details is { Lane: not null, Direction: null })
        {
            yield return new Error(DangerErrorCodes.LaneWithoutDirection, ErrorKind.Invalid, "lane");
        }
    }

    private static IEnumerable<Error> CheckType(DangerDetails details, DangerTypeDefinition type)
    {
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

    private IEnumerable<Error> FindPlaceFaults(Place place)
    {
        if (!place.IsReal)
        {
            yield return new Error(DangerErrorCodes.WrongPlace, ErrorKind.Invalid, "place");
        }
        else if (!Area.Holds(place))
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
