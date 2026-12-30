using Platform.Application;
using Platform.Dangers;
using Platform.Rides.Application;
using Platform.Rides.Application.Routes;
using Platform.Rides.Domain.Routes;

namespace Platform.Rides.Infrastructure.Routes;

internal sealed class PretendMap(ISettings settings) : IMapCompany
{
    private const double MetresInKilometre = 1000;
    private const double SecondsInHour = 3600;
    private const double WholePercent = 100;
    private const double DetourShare = 0.25;

    public async Task<IReadOnlyList<Route>> FindAsync(
        IReadOnlyList<Place> stops, RoadUser user, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(stops);
        var known = await settings.ReadAsync(cancellationToken);
        var direct = Measure(stops);

        if (direct.Metres > known.WholeNumber(RideSettings.LongestKilometres) * MetresInKilometre)
        {
            return [];
        }

        return direct.Metres == 0 ? [direct] : [direct, Measure([.. AddDetour(stops)])];

        Route Measure(IReadOnlyList<Place> line)
        {
            var metres = line.Zip(line.Skip(1), (from, to) => from.MetresTo(to)).Sum()
                * known.WholeNumber(RideSettings.RoadPercent) / WholePercent;
            var speed = known.WholeNumber(user == RoadUser.Bike ? RideSettings.BikeSpeed : RideSettings.CarSpeed);
            return new Route(
                (int)Math.Round(metres),
                (int)Math.Ceiling(metres / MetresInKilometre / speed * SecondsInHour),
                line);
        }
    }

    private static IEnumerable<Place> AddDetour(IReadOnlyList<Place> stops)
    {
        yield return stops[0];

        foreach (var (from, to) in stops.Zip(stops.Skip(1)))
        {
            yield return Place.Create(
                ((from.Latitude + to.Latitude) / 2) + ((to.Longitude - from.Longitude) * DetourShare),
                ((from.Longitude + to.Longitude) / 2) - ((to.Latitude - from.Latitude) * DetourShare));
            yield return to;
        }
    }
}
