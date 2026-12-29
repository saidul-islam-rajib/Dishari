using Platform.Domain;

namespace Platform.Evidence.Domain.Rides;

public sealed record RideLimits(
    int MostParts,
    int MostPoints,
    int MostBumps,
    int LongestShape,
    int LongestHours,
    int LongestGapMs,
    string TypeOfDrop,
    string TypeOfRise)
{
    public string TypeOf(FeltBump bump)
    {
        ArgumentNullException.ThrowIfNull(bump);
        return bump.StartsDown ? TypeOfDrop : TypeOfRise;
    }

    public Result<Unit> Check(FilmedRide ride)
    {
        ArgumentNullException.ThrowIfNull(ride);
        Error[] errors = [.. FindFaults(ride)];
        return errors.Length > 0 ? Result.Failure<Unit>(errors) : Unit.Value;
    }

    private IEnumerable<Error> FindFaults(FilmedRide ride)
    {
        var length = (ride.EndedAt - ride.StartedAt).TotalMilliseconds;

        if (length < 0 || length > TimeSpan.FromHours(LongestHours).TotalMilliseconds)
        {
            yield return Wrong(RideErrorCodes.WrongLength, "endedAt");
        }

        if (ride.Parts.Count > MostParts || ride.Parts.Any(part => part.StartedMs < 0 || part.EndedMs < part.StartedMs)
            || ride.Parts.DistinctBy(part => part.UploadId).Count() != ride.Parts.Count)
        {
            yield return Wrong(RideErrorCodes.WrongParts, "parts");
        }

        if (ride.Points.Count > MostPoints || !ride.Points.All(IsReal))
        {
            yield return Wrong(RideErrorCodes.WrongPoints, "points");
        }

        if (ride.Bumps.Count > MostBumps || !ride.Bumps.All(IsReal))
        {
            yield return Wrong(RideErrorCodes.WrongBumps, "bumps");
        }
    }

    private static bool IsReal(TrackPoint point) =>
        point.AtMs >= 0
        && new Dangers.Place(point.Latitude, point.Longitude).IsReal
        && point.AccuracyMetres >= 0
        && point.Speed is null or >= 0
        && point.Direction is null or (>= 0 and <= Dangers.Compass.FullCircle);

    private bool IsReal(FeltBump bump) =>
        bump.AtMs >= 0 && bump.Speed > 0 && double.IsFinite(bump.Strength) && bump.Shape.Count <= LongestShape;

    private static Error Wrong(string code, string field) => new(code, ErrorKind.Invalid, field);
}

public static class RideErrorCodes
{
    public const string Unknown = "rides.unknown";
    public const string AlreadyThere = "rides.already_there";
    public const string WrongLength = "rides.wrong_length";
    public const string WrongParts = "rides.wrong_parts";
    public const string WrongPoints = "rides.wrong_points";
    public const string WrongBumps = "rides.wrong_bumps";
}
