using Platform.Application;
using Platform.Domain;
using Platform.Rides.Domain.Prices;
using Platform.Rides.Domain.Trips;

namespace Platform.Rides.Application.Trips;

public sealed record CustomerTrip(
    Guid Id,
    TripState State,
    IReadOnlyList<TripStop> Stops,
    string Kind,
    PriceLevel Level,
    int Metres,
    int Seconds,
    IReadOnlyList<PricePart> Parts,
    long TotalPaisa,
    PayWay PayWay,
    TripWishes Wishes,
    string? Traveller,
    DateTimeOffset BookedAt,
    DateTimeOffset SearchUntil,
    IReadOnlyList<SearchHint> Hints,
    Guid? RiderId,
    DateTimeOffset? ExpectedAt,
    string? Code,
    int Version);

public sealed class TripWriter(IPersonalData personalData)
{
    public CustomerTrip ForCustomer(Trip trip)
    {
        ArgumentNullException.ThrowIfNull(trip);
        return new CustomerTrip(
            trip.Id.Value,
            trip.State,
            trip.Plan.Stops,
            trip.Plan.Kind,
            trip.Plan.Level,
            trip.Plan.Route.Metres,
            trip.Plan.Route.Seconds,
            trip.Plan.Price.Parts,
            trip.Plan.Price.Total(),
            trip.PayWay,
            trip.Wishes,
            trip.Traveller is { } traveller ? personalData.Reveal(traveller.NameContent) : null,
            trip.BookedAt,
            trip.SearchUntil,
            trip.Hints,
            trip.RiderId,
            trip.ExpectedAt,
            trip.State is TripState.Accepted or TripState.Arrived ? personalData.Reveal(trip.CodeContent) : null,
            trip.Version);
    }
}

public sealed record ReadTrip(Guid Id) : IQuery<CustomerTrip>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class ReadTripHandler(ITripStore trips, TripWriter writer, ICurrentUser user) : IRequestHandler<ReadTrip, CustomerTrip>
{
    public async Task<Result<CustomerTrip>> HandleAsync(ReadTrip request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return await trips.FindAsync(new TripId(request.Id), cancellationToken) is { } trip && trip.CustomerId == user.AccountId
            ? writer.ForCustomer(trip)
            : new Error(TripErrorCodes.Unknown, ErrorKind.NotFound, "id");
    }
}

public sealed record ListOpenTrips : IQuery<IReadOnlyList<CustomerTrip>>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class ListOpenTripsHandler(ITripStore trips, TripWriter writer, ICurrentUser user)
    : IRequestHandler<ListOpenTrips, IReadOnlyList<CustomerTrip>>
{
    public async Task<Result<IReadOnlyList<CustomerTrip>>> HandleAsync(ListOpenTrips request, CancellationToken cancellationToken) =>
        Result.Success<IReadOnlyList<CustomerTrip>>(
            [.. (await trips.ListOpenAsync(user.AccountId!.Value, cancellationToken)).Select(writer.ForCustomer)]);
}
