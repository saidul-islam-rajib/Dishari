using Platform.Accounts.Contracts.Events;
using Platform.Application;
using Platform.Rides.Contracts.Events;
using Platform.Tracking.Application.Meetings;
using Platform.Tracking.Application.Paths;
using Platform.Tracking.Application.Places;
using Platform.Tracking.Application.Shares;

namespace Platform.Tracking.Infrastructure.Meetings;

public sealed class TripAcceptedConsumer(MeetingNews news) : IEventConsumer<TripAccepted>
{
    public Task HandleAsync(TripAccepted integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        return news.LearnAcceptedAsync(
            integrationEvent.TripId, integrationEvent.CustomerId, integrationEvent.RiderId, integrationEvent.At, cancellationToken);
    }
}

public sealed class TripRiderLeftConsumer(MeetingNews news) : IEventConsumer<TripRiderLeft>
{
    public Task HandleAsync(TripRiderLeft integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        return news.LearnRiderLeftAsync(
            integrationEvent.TripId, integrationEvent.CustomerId, integrationEvent.RiderId, integrationEvent.At, cancellationToken);
    }
}

public sealed class TripStartedConsumer(MeetingNews news) : IEventConsumer<TripStarted>
{
    public Task HandleAsync(TripStarted integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        return news.LearnStartedAsync(
            integrationEvent.TripId, integrationEvent.CustomerId, integrationEvent.RiderId, integrationEvent.At, cancellationToken);
    }
}

public sealed class TripFinishedConsumer(MeetingNews news) : IEventConsumer<TripFinished>
{
    public Task HandleAsync(TripFinished integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        return news.LearnEndedAsync(integrationEvent.TripId, integrationEvent.CustomerId, integrationEvent.At, cancellationToken);
    }
}

public sealed class TripCancelledConsumer(MeetingNews news) : IEventConsumer<TripCancelled>
{
    public Task HandleAsync(TripCancelled integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        return news.LearnEndedAsync(integrationEvent.TripId, integrationEvent.CustomerId, integrationEvent.At, cancellationToken);
    }
}

public sealed class TripRouteChangedConsumer(MeetingNews news) : IEventConsumer<TripRouteChanged>
{
    public Task HandleAsync(TripRouteChanged integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        return news.LearnRouteChangedAsync(integrationEvent.TripId, cancellationToken);
    }
}

public sealed class LeavingConsumer(IMeetingStore meetings, IPathStore paths, IShareStore shares, IPlaceBook places) : IEventConsumer<AccountDeleted>
{
    public async Task HandleAsync(AccountDeleted integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        await meetings.ForgetAccountAsync(integrationEvent.AccountId, cancellationToken);
        await paths.ForgetAccountAsync(integrationEvent.AccountId, cancellationToken);
        await shares.ForgetAccountAsync(integrationEvent.AccountId, cancellationToken);
        await places.ForgetAsync(integrationEvent.AccountId, cancellationToken);
    }
}
