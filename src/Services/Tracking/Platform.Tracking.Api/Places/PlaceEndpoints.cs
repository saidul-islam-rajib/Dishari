using Platform.Application;
using Platform.Dangers;
using Platform.Domain;
using Platform.ServiceDefaults.Http;
using Platform.Tracking.Application.Places;
using Platform.Tracking.Contracts.Nearby;

namespace Platform.Tracking.Api.Places;

internal static class PlaceEndpoints
{
    private const string Path = "/place";

    public static void MapPlaces(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost(Path, async (SendPlace request, IDispatcher dispatcher, CancellationToken cancellationToken) =>
            (await dispatcher.SendAsync<SendPlace, Unit>(request, cancellationToken)).ToResponse());
        endpoints.MapPost($"{Path}/stop", async (IDispatcher dispatcher, CancellationToken cancellationToken) =>
            (await dispatcher.SendAsync<StopPlace, Unit>(new StopPlace(), cancellationToken)).ToResponse());
        endpoints.MapInside().MapPost(NearbyPaths.Riders, FindAsync);
    }

    private static async Task<IResult> FindAsync(AskRidersNearby ask, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var found = await dispatcher.SendAsync<FindRidersNearby, IReadOnlyList<PhonePlace>>(
            new FindRidersNearby(new Place(ask.Latitude, ask.Longitude), ask.ReachMetres), cancellationToken);
        return found.Succeeded
            ? TypedResults.Ok(found.Value.Select(one =>
                new RiderNearby(one.AccountId, one.Place.Latitude, one.Place.Longitude, one.IsStanding)))
            : found.ToResponse();
    }
}
