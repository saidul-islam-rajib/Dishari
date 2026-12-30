using Platform.Application;
using Platform.Domain;
using Platform.Rides.Application.Areas;
using Platform.Rides.Application.Changes;
using Platform.Rides.Application.Offers;
using Platform.Rides.Application.Work;
using Platform.Rides.Contracts.Events;
using Platform.Rides.Domain.Trips;

namespace Platform.Rides.Application.Trips;

public sealed class StreetMeeting(
    IWorkStore riders, IOfferStore offers, IRideKinds kinds, WorkDesk desk, IChangeSignals signals, IEventPublisher publisher, ISettings settings)
{
    public async Task<Error?> MeetAsync(Trip trip, string code, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(trip);
        ArgumentNullException.ThrowIfNull(code);
        var unknown = new Error(TripErrorCodes.UnknownRider, ErrorKind.NotFound, "riderCode");

        if (await riders.FindStreetCodeAsync(code.Trim(), desk.Now, cancellationToken) is not { } shown)
        {
            return unknown;
        }

        var account = shown.Id.Value;
        await riders.LockAsync(account, cancellationToken);
        var rider = (await offers.ListFreeAsync([account], cancellationToken)).SingleOrDefault();

        if (rider is null
            || account == trip.CustomerId
            || !rider.Standing.AllowsOn(desk.Today)
            || kinds.FindKind(rider.Standing.Vehicle) != trip.Plan.Kind
            || (await offers.ListAvoidedAsync(trip.CustomerId, cancellationToken)).Contains(account))
        {
            return unknown;
        }

        var values = await settings.ReadAsync(cancellationToken);
        riders.Remove(shown);
        trip.MeetOnStreet(account, TimeSpan.FromMinutes(values.WholeNumber(RideSettings.FreeCancelMinutes)), desk.Now);
        await publisher.PublishAsync(new TripAccepted(trip.Id.Value, trip.CustomerId, account, desk.Now), trip.Id.Value.ToString());
        await signals.TellAsync(account, cancellationToken);
        return null;
    }
}
