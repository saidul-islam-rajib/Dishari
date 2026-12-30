using Platform.Application;
using Platform.Domain;
using Platform.Live.Application.Access;
using Platform.Live.Domain.Rides;

namespace Platform.Live.Application.Rides;

public sealed record SpeedGroup(int Passes, double? SpeedKmh, double? DropKmh)
{
    public static SpeedGroup Of(SpeedSums sums)
    {
        ArgumentNullException.ThrowIfNull(sums);
        return new SpeedGroup(sums.Passes, sums.MeanSpeed(), sums.MeanDrop());
    }
}

public sealed record KindSpeed(string Name, int Rides, SpeedGroup Warned, SpeedGroup Silent);

public sealed record RideSpeeds(
    DateOnly From,
    SpeedComparison Comparison,
    int LeastPasses,
    int LeastKinds,
    bool HasEnoughKinds,
    SpeedGroup Warned,
    SpeedGroup Late,
    SpeedGroup Silent,
    IReadOnlyList<KindSpeed> Vehicles,
    IReadOnlyList<KindSpeed> Phones);

public sealed record ReadRideSpeeds : IQuery<RideSpeeds>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ViewDangers);
}

public sealed class ReadRideSpeedsHandler(IRideReportStore reports, ISettings settings, TimeProvider clock)
    : IRequestHandler<ReadRideSpeeds, RideSpeeds>
{
    public async Task<Result<RideSpeeds>> HandleAsync(ReadRideSpeeds request, CancellationToken cancellationToken)
    {
        var values = await settings.ReadAsync(cancellationToken);
        var from = RidePeriod.StartOf(values, clock);
        var kinds = await reports.SumSpeedsAsync(from, cancellationToken);
        var warned = Sum(kinds, kind => kind.Warned);
        var silent = Sum(kinds, kind => kind.Silent);
        var vehicles = Group(kinds, kind => kind.Vehicle?.ToString());
        var phones = Group(kinds, kind => kind.Phone);
        var leastPasses = values.WholeNumber(LiveSettings.ComparePasses);
        var leastKinds = values.WholeNumber(LiveSettings.CompareKinds);

        return new RideSpeeds(
            from,
            SpeedComparison.Of(warned, silent, leastPasses),
            leastPasses,
            leastKinds,
            Math.Min(vehicles.Count, phones.Count) >= leastKinds,
            SpeedGroup.Of(warned),
            SpeedGroup.Of(Sum(kinds, kind => kind.Late)),
            SpeedGroup.Of(silent),
            vehicles,
            [.. phones.Take(values.WholeNumber(LiveSettings.KindsShown))]);
    }

    private static SpeedSums Sum(IEnumerable<KindSpeeds> kinds, Func<KindSpeeds, SpeedSums> pick) =>
        kinds.Select(pick).Aggregate(SpeedSums.None, SpeedSums.Add);

    private static List<KindSpeed> Group(IReadOnlyList<KindSpeeds> kinds, Func<KindSpeeds, string?> name) =>
    [
        .. kinds
            .Where(kind => !string.IsNullOrWhiteSpace(name(kind)))
            .GroupBy(kind => name(kind)!, StringComparer.Ordinal)
            .Select(same => new KindSpeed(
                same.Key,
                same.Sum(kind => kind.Rides),
                SpeedGroup.Of(Sum(same, kind => kind.Warned)),
                SpeedGroup.Of(Sum(same, kind => kind.Silent))))
            .OrderByDescending(kind => kind.Rides)
            .ThenBy(kind => kind.Name, StringComparer.Ordinal),
    ];
}
