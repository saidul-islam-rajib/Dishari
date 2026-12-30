using Platform.Domain;
using Platform.Rides.Application.Trips;
using Platform.ServiceDefaults.Http;

namespace Platform.Rides.Api.Trips;

internal static class TripEndpoints
{
    private const string Trips = "/trips";
    private const string Checks = "/admin/ride-checks";

    public static void MapTrips(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapCommand<BookTrip, CustomerTrip>(HttpMethod.Post, Trips);
        endpoints.MapQuery<ListOpenTrips, IReadOnlyList<CustomerTrip>>($"{Trips}/open");
        endpoints.MapQuery<ReadTrip, CustomerTrip>($"{Trips}/{{id}}");
        endpoints.MapCommand<StopSearch, CustomerTrip>(HttpMethod.Post, $"{Trips}/stop-search");
        endpoints.MapQuery<ListChecks, IReadOnlyList<CheckForTeam>>(Checks);
        endpoints.MapCommand<SaveCheck, CheckForTeam>(HttpMethod.Post, Checks);
        endpoints.MapCommand<RemoveCheck, Unit>(HttpMethod.Post, $"{Checks}/remove");
    }
}
