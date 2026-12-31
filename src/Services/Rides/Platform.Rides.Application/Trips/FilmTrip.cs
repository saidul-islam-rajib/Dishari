using Platform.Application;
using Platform.Domain;
using Platform.Rides.Contracts.Events;
using Platform.Rides.Domain.Trips;

namespace Platform.Rides.Application.Trips;

public sealed record FilmTrip(Guid Id, bool IsOn) : ICommand<RiderTrip>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class FilmTripHandler(TripSteps steps, ISettings settings, IEventPublisher publisher, TimeProvider clock)
    : IRequestHandler<FilmTrip, RiderTrip>
{
    public async Task<Result<RiderTrip>> HandleAsync(FilmTrip request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.IsOn && !(await settings.ReadAsync(cancellationToken)).Switch(RideSettings.FilmsAreOn))
        {
            return new Error(TripErrorCodes.NoFilms, ErrorKind.Conflict);
        }

        return await steps.AsRiderAsync(request.Id, trip => FilmAsync(trip, request.IsOn), cancellationToken);

        async Task<Result<Unit>> FilmAsync(Trip trip, bool isOn)
        {
            var now = clock.GetUtcNow();
            var wasFilmed = trip.IsFilmed;
            var done = trip.Film(isOn, now);

            if (trip.IsFilmed && !wasFilmed)
            {
                await publisher.PublishAsync(
                    new TripFilmed(trip.Id.Value, trip.CustomerId, trip.RiderId!.Value, now), trip.Id.Value.ToString());
            }

            return done;
        }
    }
}
