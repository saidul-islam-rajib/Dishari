using Platform.Application;
using Platform.Domain;
using Platform.Rides.Application.Offers;
using Platform.Rides.Application.Trips;
using Platform.ServiceDefaults.Http;

namespace Platform.Rides.Api.Offers;

internal static class OfferEndpoints
{
    private const string Work = "/work/offer";
    private const string Trips = "/trips";

    public static void MapOffers(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapQuery<ReadOffer, OfferAnswer>(Work);
        endpoints.MapCommand<AnswerOffer, TripAnswer>(HttpMethod.Post, Work);
        endpoints.MapCommand<TakeAnyRider, CustomerTrip>(HttpMethod.Post, $"{Trips}/any-rider");
        endpoints.MapCommand<AvoidPerson, Unit>(HttpMethod.Post, $"{Trips}/avoid");
        endpoints.MapChanges();
    }
}
