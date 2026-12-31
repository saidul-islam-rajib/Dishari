using Platform.Application;
using Platform.Rides.Application.Trips;
using Platform.Rides.Contracts.Trips;
using Platform.Rides.Domain.Trips;
using Platform.ServiceDefaults.Http;

namespace Platform.Rides.Api.Trips;

internal static class FactEndpoints
{
    public static void MapTripFacts(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapInside(TripFactPaths.Caller).MapPost(TripFactPaths.OfTrip, ReadAsync);

    private static async Task<IResult> ReadAsync(AskTripFacts ask, IDispatcher dispatcher, CancellationToken cancellationToken)
    {
        var found = await dispatcher.SendAsync<ReadTripFacts, Trip>(new ReadTripFacts(ask.TripId, ask.AccountId), cancellationToken);
        return found.Succeeded ? TypedResults.Ok(Write(found.Value, ask.AccountId)) : found.ToResponse();
    }

    private static TripFacts Write(Trip trip, Guid account)
    {
        var total = trip.Ending?.TotalPaisa ?? trip.Plan.Price.Total();
        var other = trip.OtherOf(account);
        return new TripFacts(
            trip.Id.Value,
            trip.RiderId == account,
            other == Guid.Empty ? null : other,
            trip.State.ToString(),
            trip.Plan.Kind,
            trip.BookedAt,
            trip.AcceptedAt,
            trip.ArrivedAt,
            trip.StartedAt,
            trip.FinishedAt() ?? trip.ClosedAt,
            [.. trip.Plan.Stops.Select(stop => new FactPlace(stop.Place.Latitude, stop.Place.Longitude, stop.Name))],
            trip.Ending is { } ending ? new FactPlace(ending.Place.Latitude, ending.Place.Longitude, null) : null,
            trip.Ending is { } end ? (int)end.Place.MetresTo(trip.Plan.Goal()) : null,
            trip.Ending?.Reason.ToString(),
            trip.Plan.Route.Metres,
            trip.Ending?.Metres,
            [.. trip.Plan.Price.Parts.Select(part => new FactPrice(part.Kind.ToString(), part.Paisa))],
            total,
            trip.Extras.ToPay(total),
            trip.PayWay.ToString(),
            trip.CustomerPaidAt is not null,
            trip.RiderGotCashAt is not null);
    }
}
