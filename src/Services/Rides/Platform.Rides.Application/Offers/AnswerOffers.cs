using Platform.Application;
using Platform.Dangers;
using Platform.Domain;
using Platform.Rides.Application.Ratings;
using Platform.Rides.Application.Trips;
using Platform.Rides.Application.Work;
using Platform.Rides.Contracts.Events;
using Platform.Rides.Domain.Offers;
using Platform.Rides.Domain.Prices;
using Platform.Rides.Domain.Trips;

namespace Platform.Rides.Application.Offers;

public sealed record OfferView(
    Guid Id,
    PersonRecord Customer,
    DateTimeOffset EndsAt,
    PriceLevel Level,
    int MetresToPickup,
    int SecondsToPickup,
    Place PickupArea,
    Place GoalArea,
    int Stops,
    int Metres,
    int Seconds,
    long TotalPaisa,
    long FeePaisa,
    long EarnPaisa,
    PayWay PayWay,
    bool IsChosen,
    bool IsOnTheWayHome,
    IReadOnlyList<string> Notices);

public sealed record OfferAnswer(OfferView? Offer);

public sealed record ReadOffer : IQuery<OfferAnswer>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class ReadOfferHandler(
    IOfferStore offers, ITripStore trips, IWorkStore riders, RecordReader records, ICurrentUser user, TimeProvider clock)
    : IRequestHandler<ReadOffer, OfferAnswer>
{
    private const int AreaDecimals = 2;

    public async Task<Result<OfferAnswer>> HandleAsync(ReadOffer request, CancellationToken cancellationToken)
    {
        var account = user.AccountId!.Value;
        var now = clock.GetUtcNow();

        if (await offers.FindForRiderAsync(account, cancellationToken) is not { } offer
            || !offer.IsWaitingAt(now)
            || await trips.FindAsync(offer.TripId, cancellationToken) is not { } trip)
        {
            return new OfferAnswer(null);
        }

        var plan = trip.Plan;
        var notices = await riders.ListNoticesAsync(now, cancellationToken);
        var rider = await riders.FindAsync(account, cancellationToken);
        return new OfferAnswer(new OfferView(
            offer.Id.Value,
            await records.ReadAsync(trip.CustomerId, TripPerson.Customer, cancellationToken),
            offer.EndsAt,
            plan.Level,
            offer.Metres,
            offer.Seconds,
            Blur(plan.Pickup()),
            Blur(plan.Goal()),
            plan.Stops.Count - 2,
            plan.Route.Metres,
            plan.Route.Seconds,
            plan.Price.Total(),
            plan.FeePaisa,
            plan.Price.Total() - plan.FeePaisa,
            trip.PayWay,
            trip.Wishes.RiderId == account,
            rider?.Home?.Goal is not null,
            [.. notices.Where(notice => notice.IsAbout(plan.Stops.Select(stop => stop.Place).Concat(plan.Route.Line), now)).Select(notice => notice.Text)]));
    }

    private static Place Blur(Place place) =>
        new(Math.Round(place.Latitude, AreaDecimals), Math.Round(place.Longitude, AreaDecimals));
}

public sealed record AnswerOffer(Guid Id, bool Accepts) : ICommand<TripAnswer>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed record TripAnswer(Guid? TripId);

public sealed class AnswerOfferHandler(
    IOfferStore offers, ITripStore trips, IWorkStore riders, WorkDesk desk, IChangeSignals signals, IEventPublisher publisher, ISettings settings, ICurrentUser user)
    : IRequestHandler<AnswerOffer, TripAnswer>
{
    public async Task<Result<TripAnswer>> HandleAsync(AnswerOffer request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var account = user.AccountId!.Value;
        var id = new OfferId(request.Id);

        if (await offers.FindTripAsync(id, account, cancellationToken) is not { } tripId)
        {
            return new Error(OfferErrorCodes.Gone, ErrorKind.Conflict);
        }

        await trips.LockAsync(tripId.Value, cancellationToken);
        await riders.LockAsync(account, cancellationToken);
        var offer = (await offers.FindAsync(id, cancellationToken))!;
        var trip = (await trips.FindAsync(tripId, cancellationToken))!;

        if (offer.State == OfferState.Accepted && request.Accepts && trip.RiderId == account)
        {
            return new TripAnswer(tripId.Value);
        }

        if (!offer.IsWaitingAt(desk.Now) || !trip.IsWantedAt(desk.Now))
        {
            return new Error(OfferErrorCodes.Gone, ErrorKind.Conflict);
        }

        if (!request.Accepts)
        {
            offer.Close(OfferState.Refused);
            return new TripAnswer(null);
        }

        if (await riders.FindAsync(account, cancellationToken) is not { IsOnline: true } rider || !rider.Standing.AllowsOn(desk.Today))
        {
            return new Error(OfferErrorCodes.Gone, ErrorKind.Conflict);
        }

        offer.Close(OfferState.Accepted);
        var before = trip.RiderId;
        var values = await settings.ReadAsync(cancellationToken);
        var rule = new AcceptRule(
            TimeSpan.FromMinutes(values.WholeNumber(RideSettings.RematchLateMinutes)),
            TimeSpan.FromMinutes(values.WholeNumber(RideSettings.FreeCancelMinutes)));
        trip.Accept(account, new OfferWay(offer.Metres, offer.Seconds), rule, desk.Now);

        if (before is { } gone)
        {
            await publisher.PublishAsync(new TripRiderLeft(tripId.Value, trip.CustomerId, gone, desk.Now), tripId.Value.ToString());
            await signals.TellAsync(gone, cancellationToken);
        }

        rider.CountTripHome(desk.Today);
        await publisher.PublishAsync(new TripAccepted(tripId.Value, trip.CustomerId, account, desk.Now), tripId.Value.ToString());
        await signals.TellAsync(trip.CustomerId, cancellationToken);
        await signals.TellAsync(account, cancellationToken);
        return new TripAnswer(tripId.Value);
    }
}

public sealed record TakeAnyRider(Guid Id) : ICommand<CustomerTrip>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class TakeAnyRiderHandler(ITripStore trips, TripWriter writer, ICurrentUser user) : IRequestHandler<TakeAnyRider, CustomerTrip>
{
    public async Task<Result<CustomerTrip>> HandleAsync(TakeAnyRider request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        await trips.LockAsync(request.Id, cancellationToken);

        if (await trips.FindAsync(new TripId(request.Id), cancellationToken) is not { } trip || trip.CustomerId != user.AccountId)
        {
            return new Error(TripErrorCodes.Unknown, ErrorKind.NotFound, "id");
        }

        var taken = trip.TakeAnyRider();
        return taken.Succeeded ? writer.ForCustomer(trip) : Result.Failure<CustomerTrip>(taken.Errors);
    }
}

public sealed record AvoidPerson(Guid TripId, bool Avoids) : ICommand<Unit>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class AvoidPersonHandler(ITripStore trips, IOfferStore offers, ICurrentUser user, TimeProvider clock)
    : IRequestHandler<AvoidPerson, Unit>
{
    public async Task<Result<Unit>> HandleAsync(AvoidPerson request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var account = user.AccountId!.Value;
        var trip = await trips.FindAsync(new TripId(request.TripId), cancellationToken);

        if (trip?.OtherOf(account) is not { } other)
        {
            return new Error(TripErrorCodes.Unknown, ErrorKind.NotFound, "tripId");
        }

        await trips.LockAsync(account, cancellationToken);
        var known = await offers.FindAvoidanceAsync(account, other, cancellationToken);

        if (request.Avoids && known is null)
        {
            offers.Add(new Avoidance(new AvoidanceId(Guid.CreateVersion7()), account, other, clock.GetUtcNow()));
        }

        if (!request.Avoids && known is not null)
        {
            offers.Remove(known);
        }

        return Unit.Value;
    }
}
