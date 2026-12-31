using Platform.Application;
using Platform.Domain;
using Platform.Rides.Domain.Cancelling;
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
    IReadOnlyList<CarriedPart> Fines,
    long CreditPaisa,
    long ToPayPaisa,
    PayWay PayWay,
    TripWishes Wishes,
    string? Traveller,
    DateTimeOffset BookedAt,
    DateTimeOffset SearchUntil,
    IReadOnlyList<SearchHint> Hints,
    Guid? RiderId,
    DateTimeOffset? ExpectedAt,
    DateTimeOffset? FreeUntil,
    ApproachState? Approach,
    string? Code,
    ShownChange? Change,
    DateTimeOffset? ArrivedAt,
    DateTimeOffset? StartedAt,
    TripEnding? Ending,
    DateTimeOffset? CustomerPaidAt,
    DateTimeOffset? RiderGotCashAt,
    bool IsFilmed,
    int Version);

public sealed class TripWriter(IPersonalData personalData, TimeProvider clock)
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
            trip.Extras.Fines,
            trip.Extras.CreditPaisa(),
            trip.Extras.ToPay(trip.Ending?.TotalPaisa ?? trip.Plan.Price.Total()),
            trip.PayWay,
            trip.Wishes,
            trip.Traveller is { } traveller ? personalData.Reveal(traveller.NameContent) : null,
            trip.BookedAt,
            trip.SearchUntil,
            trip.Hints,
            trip.RiderId,
            trip.ExpectedAt,
            trip.FreeUntil,
            trip.Approach?.State,
            trip.State is TripState.Accepted or TripState.Arrived or TripState.Riding ? personalData.Reveal(trip.CodeContent) : null,
            Show(trip),
            trip.ArrivedAt,
            trip.StartedAt,
            trip.Ending,
            trip.CustomerPaidAt,
            trip.RiderGotCashAt,
            trip.IsFilmed,
            trip.Version);
    }

    public RiderTrip ForRider(Trip trip)
    {
        ArgumentNullException.ThrowIfNull(trip);
        var total = trip.Ending?.TotalPaisa ?? trip.Plan.Price.Total();
        var fee = trip.Ending?.FeePaisa ?? trip.Plan.FeePaisa;
        return new RiderTrip(
            trip.Id.Value,
            trip.State,
            trip.CustomerId,
            trip.Traveller is { } traveller ? personalData.Reveal(traveller.NameContent) : null,
            trip.IsOpen ? trip.Plan.Stops : [],
            trip.Plan.Kind,
            trip.Plan.Level,
            trip.PickupMetres,
            trip.Plan.Route.Metres,
            trip.Plan.Route.Seconds,
            total,
            fee,
            total - fee,
            trip.Extras.FinePaisa(),
            trip.Extras.ToPay(total),
            trip.PayWay,
            trip.Wishes.IsQuiet,
            trip.Wishes.Pickup,
            trip.Wishes.FindMe,
            trip.AcceptedAt,
            trip.ExpectedAt,
            trip.FreeUntil,
            trip.Approach?.State,
            trip.ArrivedAt,
            trip.StartedAt,
            trip.RiderGotCashAt,
            Show(trip),
            trip.Ending,
            trip.WrongCodes,
            trip.IsFilmed,
            trip.Version);
    }

    private ShownChange? Show(Trip trip) => trip.Change is not { } change
        ? null
        : new ShownChange(
            change.QuoteId,
            change.StateAt(clock.GetUtcNow()),
            change.Plan.Stops,
            change.Plan.Route.Metres,
            change.Plan.Route.Seconds,
            trip.PriceOf(change).Total(),
            trip.PriceOf(change).Total() - change.Plan.FeePaisa,
            change.EndsAt);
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
