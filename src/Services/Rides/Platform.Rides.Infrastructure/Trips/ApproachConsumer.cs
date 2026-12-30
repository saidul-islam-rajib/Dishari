using Platform.Application;
using Platform.Rides.Application.Cancelling;
using Platform.Rides.Domain.Cancelling;
using Platform.Tracking.Contracts.Events;

namespace Platform.Rides.Infrastructure.Trips;

public sealed class ApproachConsumer(ApproachNews news) : IEventConsumer<RiderApproachChanged>
{
    public Task HandleAsync(RiderApproachChanged integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        var state = integrationEvent.State switch
        {
            RiderApproach.Standing => ApproachState.Standing,
            RiderApproach.WrongWay => ApproachState.WrongWay,
            RiderApproach.AtPickup => ApproachState.AtPickup,
            _ => ApproachState.Coming,
        };
        return news.LearnAsync(integrationEvent.TripId, integrationEvent.RiderId, state, integrationEvent.At, cancellationToken);
    }
}
