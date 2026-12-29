using Platform.Dangers;
using Platform.Domain;
using Platform.Live.Domain.DangerTypes;
using Platform.Live.Domain.Roads;

namespace Platform.Live.Domain.Dangers;

public sealed record HoleMapLimits : DangerLimits
{
    public required int MergeWithinMetres { get; init; }

    public required int MaximumTogether { get; init; }

    public required int CoveredWithinMetres { get; init; }

    public required double CellDegrees { get; init; }

    public required int MaximumCells { get; init; }

    public required RoadLimits Roads { get; init; }
}

public sealed class DangerRules(HoleMapLimits limits)
{
    private readonly DangerChecks _checks = new(limits);

    public HoleMapLimits Limits => limits;

    public Area Area => _checks.Area;

    public Result<Unit> Check(DangerDetails details, DangerTypeDefinition type) => _checks.Check(details, type);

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
}
