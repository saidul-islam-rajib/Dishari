using Platform.Application;
using Platform.Rides.Contracts.Events;
using Platform.Support.Contracts.Events;
using Platform.Talk.Application.Notices;
using Platform.Tracking.Contracts.Events;

namespace Platform.Talk.Infrastructure.Notices;

public sealed class ArrivalConsumer(RideNotices notices) : IEventConsumer<ArrivalChanged>
{
    public Task HandleAsync(ArrivalChanged integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        return notices.ArrivalAsync(
            integrationEvent.TripId,
            integrationEvent.CustomerId,
            integrationEvent.Goal == ArrivalGoal.Pickup,
            integrationEvent.ArrivesAt,
            integrationEvent.At,
            cancellationToken);
    }
}

public sealed class RiderHereConsumer(RideNotices notices, IRidePeople people) : IEventConsumer<RiderApproachChanged>
{
    public async Task HandleAsync(RiderApproachChanged integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);

        if (integrationEvent.State == RiderApproach.AtPickup
            && await people.FindCustomerAsync(integrationEvent.TripId, integrationEvent.RiderId, cancellationToken) is { } customer)
        {
            await notices.RiderHereAsync(integrationEvent.TripId, customer, integrationEvent.At, cancellationToken);
        }
    }
}

public sealed class TripStartedConsumer(RideNotices notices) : IEventConsumer<TripStarted>
{
    public Task HandleAsync(TripStarted integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        return notices.StartedAsync(integrationEvent.TripId, integrationEvent.At, cancellationToken);
    }
}

public sealed class TripFilmedConsumer(NoticeDesk desk) : IEventConsumer<TripFilmed>
{
    public Task HandleAsync(TripFilmed integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        return desk.TellAsync(
            integrationEvent.CustomerId, NoticeKeys.Filmed, integrationEvent.TripId, integrationEvent.At, cancellationToken);
    }
}

public sealed class RouteChangedConsumer(NoticeDesk desk) : IEventConsumer<TripRouteChanged>
{
    public async Task HandleAsync(TripRouteChanged integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);

        if (integrationEvent.RiderId is { } rider)
        {
            await desk.TellAsync(rider, NoticeKeys.RouteChanged, integrationEvent.TripId, integrationEvent.At, cancellationToken);
        }
    }
}

public sealed class UnusualRideConsumer(NoticeDesk desk) : IEventConsumer<TripLooksUnusual>
{
    public async Task HandleAsync(TripLooksUnusual integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);

        foreach (var person in new[] { integrationEvent.CustomerId, integrationEvent.RiderId })
        {
            await desk.TellAsync(person, NoticeKeys.IsAllOkay, integrationEvent.TripId, integrationEvent.At, cancellationToken);
        }
    }
}

public sealed class TicketAnsweredConsumer(NoticeDesk desk) : IEventConsumer<TicketAnswered>
{
    public Task HandleAsync(TicketAnswered integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        return desk.TellAsync(
            integrationEvent.AccountId, NoticeKeys.Answered, integrationEvent.TicketId, integrationEvent.At, cancellationToken);
    }
}
