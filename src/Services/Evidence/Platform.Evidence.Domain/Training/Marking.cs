using Platform.Domain;

namespace Platform.Evidence.Domain.Training;

public enum MarkingAnswer
{
    Seen,
    CantTell,
}

public sealed record MarkedBox(string Type, double Left, double Top, double Width, double Height)
{
    private const double Whole = 1;
    private const double Rounding = 1e-6;

    public bool FitsWith(double smallestSide) =>
        Left >= 0
        && Top >= 0
        && Width >= smallestSide
        && Height >= smallestSide
        && Left + Width <= Whole + Rounding
        && Top + Height <= Whole + Rounding;
}

public sealed record Marking(
    MarkingAnswer Answer, IReadOnlyList<MarkedBox> Boxes, string? Light, string? Weather, IReadOnlyList<string> Hindrances)
{
    public bool IsSameAs(Marking? other) =>
        other is not null
        && Answer == other.Answer
        && Light == other.Light
        && Weather == other.Weather
        && Boxes.SequenceEqual(other.Boxes)
        && Hindrances.SequenceEqual(other.Hindrances);
}

public sealed record MarkNames(
    IReadOnlySet<string> Types, IReadOnlySet<string> Lights, IReadOnlySet<string> Weathers, IReadOnlySet<string> Hindrances);

public sealed class MarkRules(MarkNames names, int mostBoxes, double smallestSide)
{
    public Result<Unit> Check(Marking marking)
    {
        ArgumentNullException.ThrowIfNull(marking);
        Error[] errors = [.. marking.Answer == MarkingAnswer.CantTell ? FindFaultsWhenUnsure(marking) : FindFaults(marking)];
        return errors.Length > 0 ? Result.Failure<Unit>(errors) : Unit.Value;
    }

    private static IEnumerable<Error> FindFaultsWhenUnsure(Marking marking)
    {
        if (marking.Boxes.Count > 0)
        {
            yield return new Error(TrainingErrorCodes.UnsureWithBoxes, ErrorKind.Invalid, "boxes");
        }
    }

    private IEnumerable<Error> FindFaults(Marking marking)
    {
        if (marking.Boxes.Count > mostBoxes)
        {
            yield return new Error(
                TrainingErrorCodes.TooManyBoxes, ErrorKind.Invalid, "boxes", new Dictionary<string, object> { ["limit"] = mostBoxes });
        }

        if (!marking.Boxes.All(box => names.Types.Contains(box.Type)))
        {
            yield return new Error(TrainingErrorCodes.UnknownName, ErrorKind.Invalid, "boxes");
        }

        if (!marking.Boxes.All(box => box.FitsWith(smallestSide)))
        {
            yield return new Error(TrainingErrorCodes.BoxOutside, ErrorKind.Invalid, "boxes");
        }

        if (marking.Light is null || !names.Lights.Contains(marking.Light))
        {
            yield return new Error(TrainingErrorCodes.UnknownName, ErrorKind.Invalid, "light");
        }

        if (marking.Weather is null || !names.Weathers.Contains(marking.Weather))
        {
            yield return new Error(TrainingErrorCodes.UnknownName, ErrorKind.Invalid, "weather");
        }

        if (!marking.Hindrances.All(names.Hindrances.Contains))
        {
            yield return new Error(TrainingErrorCodes.UnknownName, ErrorKind.Invalid, "hindrances");
        }
    }
}

public static class TrainingErrorCodes
{
    public const string Unknown = "training.unknown";
    public const string GuideFull = "training.guide_full";
    public const string NotHeld = "training.not_held";
    public const string NotDisputed = "training.not_disputed";
    public const string NoPicture = "training.no_picture";
    public const string RiderPicturesOff = "training.rider_pictures_off";
    public const string BoxOutside = "training.box_outside";
    public const string TooManyBoxes = "training.too_many_boxes";
    public const string UnsureWithBoxes = "training.unsure_with_boxes";
    public const string UnknownName = "training.unknown_name";
    public const string EmptySet = "training.empty_set";
    public const string SameSet = "training.same_set";
    public const string UnknownSet = "training.unknown_set";
}
