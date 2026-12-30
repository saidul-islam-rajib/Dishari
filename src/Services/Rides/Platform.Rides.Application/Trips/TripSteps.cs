using Platform.Application;
using Platform.Domain;
using Platform.Rides.Application.Fines;
using Platform.Rides.Application.Work;
using Platform.Rides.Contracts.Events;
using Platform.Rides.Domain.Trips;

namespace Platform.Rides.Application.Trips;

public sealed class TripSteps(
    ITripStore trips, IWorkStore riders, FineDesk fines, TripWriter writer, IChangeSignals signals, IEventPublisher publisher, ICurrentUser user, TimeProvider clock)
{
    public DateTimeOffset When(Trip trip, DateTimeOffset? asked)
    {
        ArgumentNullException.ThrowIfNull(trip);
        var now = clock.GetUtcNow();
        var last = trip.Steps[^1].At;
        return asked is { } at && at < now ? (at > last ? at.ToUniversalTime() : last) : now;
    }

    public async Task<Result<RiderTrip>> AsRiderAsync(Guid id, Func<Trip, Task<Result<Unit>>> step, CancellationToken cancellationToken)
    {
        var done = await RunAsync(id, (trip, account) => trip.RiderId == account ? step(trip) : Stranger(), cancellationToken);
        return done.Succeeded ? writer.ForRider(done.Value) : Result.Failure<RiderTrip>(done.Errors);
    }

    public async Task<Result<CustomerTrip>> AsCustomerAsync(Guid id, Func<Trip, Task<Result<Unit>>> step, CancellationToken cancellationToken)
    {
        var done = await RunAsync(id, (trip, account) => trip.CustomerId == account ? step(trip) : Stranger(), cancellationToken);
        return done.Succeeded ? writer.ForCustomer(done.Value) : Result.Failure<CustomerTrip>(done.Errors);
    }

    public async Task<Result<Trip>> RunAsync(Guid id, Func<Trip, Guid, Task<Result<Unit>>> step, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(step);
        await trips.LockAsync(id, cancellationToken);

        if (await trips.FindAsync(new TripId(id), cancellationToken) is not { } trip)
        {
            return Unknown();
        }

        var before = trip.Version;
        var done = await step(trip, user.AccountId!.Value);

        if (trip.Version != before)
        {
            await signals.TellAsync(trip.CustomerId, cancellationToken);

            if (trip.RiderId is { } rider)
            {
                await signals.TellAsync(rider, cancellationToken);
            }
        }

        return done.Succeeded ? trip : Result.Failure<Trip>(done.Errors);
    }

    public async Task<Result<Unit>> EndAsync(Trip trip, Func<Result<Unit>> end, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(trip);
        ArgumentNullException.ThrowIfNull(end);
        var before = trip.State;
        var done = end();

        if (done.Succeeded && before != trip.State)
        {
            await trips.LockAsync(trip.CustomerId, cancellationToken);

            if (await trips.FindCustomerAsync(trip.CustomerId, cancellationToken) is not { } customer)
            {
                customer = new Customer(new CustomerId(trip.CustomerId));
                trips.Add(customer);
            }

            customer.CountRide();
            await fines.SettleAsync(trip, cancellationToken);
            var ending = trip.Ending!;
            await riders.CountTripAsync(trip.RiderId!.Value, ending.Metres, cancellationToken);
            await publisher.PublishAsync(
                new TripFinished(
                    trip.Id.Value, trip.CustomerId, trip.RiderId!.Value, ending.Metres, ending.Reason != EndReason.Arrived, trip.Steps[^1].At),
                trip.Id.Value.ToString());
        }

        return done;
    }

    private static Task<Result<Unit>> Stranger() => Task.FromResult<Result<Unit>>(Unknown());

    private static Error Unknown() => new(TripErrorCodes.Unknown, ErrorKind.NotFound, "id");
}
