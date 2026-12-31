using Platform.Domain;
using Platform.Rides.Application.Trips;
using Platform.ServiceDefaults.Http;

namespace Platform.Rides.Api.Trips;

internal static class TripEndpoints
{
    private const string Trips = "/trips";
    private const string Work = "/work/trip";
    private const string Checks = "/admin/ride-checks";

    public static void MapTrips(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapCommand<BookTrip, CustomerTrip>(HttpMethod.Post, Trips);
        endpoints.MapQuery<ListOpenTrips, IReadOnlyList<CustomerTrip>>($"{Trips}/open");
        endpoints.MapQuery<ReadTrip, CustomerTrip>($"{Trips}/{{id}}");
        endpoints.MapCommand<StopSearch, CustomerTrip>(HttpMethod.Post, $"{Trips}/stop-search");
        endpoints.MapCommand<TakeAnotherRider, CustomerTrip>(HttpMethod.Post, $"{Trips}/another-rider");
        endpoints.MapCommand<RenewTripCode, CustomerTrip>(HttpMethod.Post, $"{Trips}/new-code");
        endpoints.MapCommand<AskChange, CustomerTrip>(HttpMethod.Post, $"{Trips}/change");
        endpoints.MapCommand<DropChange, CustomerTrip>(HttpMethod.Post, $"{Trips}/drop-change");
        endpoints.MapCommand<AnswerChange, RiderTrip>(HttpMethod.Post, $"{Work}/change");
        endpoints.MapCommand<EndOwnTrip, CustomerTrip>(HttpMethod.Post, $"{Trips}/end");
        endpoints.MapCommand<ConfirmCash, Unit>(HttpMethod.Post, $"{Trips}/cash");
        endpoints.MapQuery<ReadRiderTrip, RiderTripAnswer>(Work);
        endpoints.MapCommand<ArriveAtPickup, RiderTrip>(HttpMethod.Post, $"{Work}/arrive");
        endpoints.MapCommand<StartTrip, RiderTrip>(HttpMethod.Post, $"{Work}/start");
        endpoints.MapCommand<FilmTrip, RiderTrip>(HttpMethod.Post, $"{Work}/film");
        endpoints.MapCommand<FinishTrip, RiderTrip>(HttpMethod.Post, $"{Work}/finish");
        endpoints.MapCommand<EndTripEarly, RiderTrip>(HttpMethod.Post, $"{Work}/end-early");
        endpoints.MapQuery<ListChecks, IReadOnlyList<CheckForTeam>>(Checks);
        endpoints.MapCommand<SaveCheck, CheckForTeam>(HttpMethod.Post, Checks);
        endpoints.MapCommand<RemoveCheck, Unit>(HttpMethod.Post, $"{Checks}/remove");
    }
}
