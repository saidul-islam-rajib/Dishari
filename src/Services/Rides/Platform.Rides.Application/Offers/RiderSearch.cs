using Platform.Application;
using Platform.Dangers;
using Platform.Domain;
using Platform.Rides.Application.Areas;
using Platform.Rides.Application.Changes;
using Platform.Rides.Application.Routes;
using Platform.Rides.Application.Trips;
using Platform.Rides.Application.Work;
using Platform.Rides.Domain.Offers;
using Platform.Rides.Domain.Prices;
using Platform.Rides.Domain.Trips;
using Platform.Rides.Domain.Work;

namespace Platform.Rides.Application.Offers;

public sealed class RiderSearch(
    ITripStore trips,
    IOfferStore offers,
    IWorkStore riders,
    CandidateFinder candidates,
    RouteFinder routes,
    IChangeSignals signals,
    IUnitOfWork work,
    ISettings settings,
    TimeProvider clock)
{
    public async Task LookAsync(CancellationToken cancellationToken)
    {
        foreach (var trip in await offers.ListDueAsync(clock.GetUtcNow(), cancellationToken))
        {
            await StepAsync(trip, cancellationToken);
        }
    }

    public async Task StepAsync(TripId id, CancellationToken cancellationToken)
    {
        var trip = await RunAsync(token => PrepareAsync(id, token), cancellationToken);

        if (trip is null)
        {
            return;
        }

        var found = await candidates.FindAsync(trip, cancellationToken);
        var way = found.Best is { } best ? await MeasureAsync(best, trip, cancellationToken) : null;
        await RunAsync(token => OfferAsync(id, found, way, token), cancellationToken);
    }

    private async Task<Trip?> RunAsync(Func<CancellationToken, Task<Trip?>> step, CancellationToken cancellationToken)
    {
        Trip? trip = null;
        await work.ExecuteAsync(
            async token =>
            {
                trip = await step(token);
                return Result.Success(Unit.Value);
            },
            keepChangesOnFailure: false,
            cancellationToken);
        return trip;
    }

    private async Task<Trip?> PrepareAsync(TripId id, CancellationToken cancellationToken)
    {
        await trips.LockAsync(id.Value, cancellationToken);
        var now = clock.GetUtcNow();

        if (await trips.FindAsync(id, cancellationToken) is not { } trip || !trip.IsWantedAt(now))
        {
            return null;
        }

        if (await offers.FindWaitingAsync(id, cancellationToken) is { } waiting)
        {
            if (waiting.IsWaitingAt(now))
            {
                return null;
            }

            waiting.Close(OfferState.Silent);
            await signals.TellAsync(waiting.RiderId, cancellationToken);
        }

        if (now < trip.SearchUntil || trip.State == TripState.Accepted)
        {
            return trip;
        }

        trip.GiveUp(now);
        await signals.TellAsync(trip.CustomerId, cancellationToken);
        return null;
    }

    private async Task<OfferWay> MeasureAsync(Candidate candidate, Trip trip, CancellationToken cancellationToken)
    {
        var found = await routes.FindAsync([candidate.Place, trip.Plan.Pickup()], trip.Plan.User, cancellationToken);
        return found.Succeeded
            ? new OfferWay(found.Value[0].Metres, found.Value[0].Seconds)
            : new OfferWay((int)candidate.Metres, 0);
    }

    private async Task<Trip?> OfferAsync(TripId id, CandidateAnswer found, OfferWay? way, CancellationToken cancellationToken)
    {
        await trips.LockAsync(id.Value, cancellationToken);

        if (await trips.FindAsync(id, cancellationToken) is not { } trip
            || !trip.IsWantedAt(clock.GetUtcNow())
            || await offers.FindWaitingAsync(id, cancellationToken) is not null)
        {
            return null;
        }

        if (trip.Tell(found.Hints))
        {
            await signals.TellAsync(trip.CustomerId, cancellationToken);
        }

        if (found.Best is not { } best)
        {
            return null;
        }

        await riders.LockAsync(best.AccountId, cancellationToken);

        if ((await offers.ListFreeAsync([best.AccountId], cancellationToken)).Count == 0)
        {
            return null;
        }

        var now = clock.GetUtcNow();
        var seconds = (await settings.ReadAsync(cancellationToken)).Seconds(RideSettings.OfferSeconds);
        offers.Add(new Offer(new OfferId(Guid.CreateVersion7()), id, best.AccountId, way!, now, now + seconds));
        await signals.TellAsync(best.AccountId, cancellationToken);
        return trip;
    }
}

public sealed record Candidate(Guid AccountId, Place Place, double Metres, DateTimeOffset WaitingSince);

public sealed record CandidateAnswer(Candidate? Best, IReadOnlyList<SearchHint> Hints);

public sealed class CandidateFinder(
    INearbyRiders nearby, IOfferStore offers, ITripStore trips, IRideKinds kinds, ISettings settings, WorkDesk desk, TimeProvider clock)
{
    private const double SameArrivalMetres = 300;

    public async Task<CandidateAnswer> FindAsync(Trip trip, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(trip);
        var values = await settings.ReadAsync(cancellationToken);
        var limits = await desk.ReadLimitsAsync(cancellationToken);
        var now = clock.GetUtcNow();
        var pickup = trip.Plan.Pickup();
        var near = (await nearby.FindAsync(pickup, values.WholeNumber(RideSettings.ReachMetres), cancellationToken))
            .Where(one => one.AccountId != trip.CustomerId)
            .DistinctBy(one => one.AccountId)
            .ToDictionary(one => one.AccountId);
        var asked = await offers.ListAsync(trip.Id, cancellationToken);
        var again = now.AddMinutes(-values.WholeNumber(RideSettings.AskAgainMinutes));
        var refused = asked.Where(offer => offer.State != OfferState.Silent || offer.SentAt > again).Select(offer => offer.RiderId)
            .Concat(await offers.ListAvoidedAsync(trip.CustomerId, cancellationToken)).ToHashSet();
        var customer = await trips.FindCustomerAsync(trip.CustomerId, cancellationToken);
        var fitting = (await offers.ListFreeAsync(near.Keys, cancellationToken))
            .Where(rider => near[rider.Id.Value].IsStanding && !refused.Contains(rider.Id.Value) && Fits(rider))
            .Select(rider => new Candidate(
                rider.Id.Value, near[rider.Id.Value].Place, near[rider.Id.Value].Place.MetresTo(pickup), rider.OnlineSince!.Value))
            .ToList();

        if (trip.RiderId is { } late && near.TryGetValue(late, out var coming))
        {
            var left = coming.Place.MetresTo(pickup);
            fitting.RemoveAll(one => one.Metres >= left);
        }

        return trip.State == TripState.Accepted ? new CandidateAnswer(Nearest(fitting), []) : Choose(trip, fitting);

        bool Fits(Rider rider) =>
            rider.StateAt(now, desk.Today, limits) is WorkState.Online or WorkState.RestSoon
            && kinds.FindKind(rider.Standing.Vehicle) == trip.Plan.Kind
            && rider.Choices.TakesRides
            && (trip.Plan.Level != PriceLevel.Saver || rider.Choices.TakesSaver)
            && (!rider.Choices.OnlyWomen || (customer?.IsWoman == true && trip.Traveller is null))
            && (!trip.Wishes.WantsWoman || rider.Standing.IsWoman == true)
            && (rider.Home is null || rider.Home.IsOnTheWay(pickup, trip.Plan.Goal(), values.WholeNumber(RideSettings.HomeNearerPercent)));
    }

    private static Candidate? Nearest(List<Candidate> fitting) => fitting.MinBy(one => one.Metres);

    private static CandidateAnswer Choose(Trip trip, List<Candidate> fitting)
    {
        List<SearchHint> hints = [];

        if (trip.Wishes.RiderId is { } wished && !trip.Hints.Contains(SearchHint.ChosenRiderGone))
        {
            if (fitting.Find(one => one.AccountId == wished) is { } chosen)
            {
                return new CandidateAnswer(chosen, hints);
            }

            hints.Add(SearchHint.ChosenRiderGone);
        }

        var best = trip.Plan.Level == PriceLevel.Quick
            ? Nearest(fitting)
            : fitting.OrderBy(one => (int)(one.Metres / SameArrivalMetres)).ThenBy(one => one.WaitingSince).FirstOrDefault();

        if (best is null && trip.Wishes.WantsWoman)
        {
            hints.Add(SearchHint.NoWomanNearby);
        }

        return new CandidateAnswer(best, hints);
    }
}
