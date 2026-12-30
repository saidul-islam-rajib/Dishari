using Platform.Accounts.Contracts.Events;
using Platform.Application;
using Platform.Rides.Contracts.Events;
using Platform.Talk.Application.Chats;
using Platform.Talk.Application.Notices;

namespace Platform.Talk.Infrastructure.Chats;

public sealed class TripAcceptedConsumer(ChatNews news, RideNotices notices) : IEventConsumer<TripAccepted>
{
    public async Task HandleAsync(TripAccepted integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        await news.BeginAsync(
            new ChatRide(integrationEvent.TripId, integrationEvent.CustomerId, integrationEvent.RiderId), integrationEvent.At, cancellationToken);
        await notices.AcceptedAsync(integrationEvent.TripId, integrationEvent.CustomerId, integrationEvent.At, cancellationToken);
    }
}

public sealed class TripRiderLeftConsumer(ChatNews news, RideNotices notices) : IEventConsumer<TripRiderLeft>
{
    public async Task HandleAsync(TripRiderLeft integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        await news.EndAsync(
            new ChatRide(integrationEvent.TripId, integrationEvent.CustomerId, integrationEvent.RiderId), integrationEvent.At, cancellationToken);
        await notices.RiderLeftAsync(integrationEvent.TripId, integrationEvent.CustomerId, integrationEvent.At, cancellationToken);
    }
}

public sealed class TripFinishedConsumer(ChatNews news, RideNotices notices) : IEventConsumer<TripFinished>
{
    public async Task HandleAsync(TripFinished integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        await news.EndAsync(
            new ChatRide(integrationEvent.TripId, integrationEvent.CustomerId, integrationEvent.RiderId), integrationEvent.At, cancellationToken);
        await notices.FinishedAsync(integrationEvent.TripId, integrationEvent.CustomerId, integrationEvent.At, cancellationToken);
    }
}

public sealed class TripCancelledConsumer(ChatNews news, RideNotices notices) : IEventConsumer<TripCancelled>
{
    public async Task HandleAsync(TripCancelled integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        await news.EndAsync(
            new ChatRide(integrationEvent.TripId, integrationEvent.CustomerId, integrationEvent.RiderId), integrationEvent.At, cancellationToken);
        await notices.CancelledAsync(integrationEvent.TripId, integrationEvent.CustomerId, integrationEvent.RiderId, integrationEvent.At, cancellationToken);
    }
}

public sealed class LeavingConsumer(IChatStore chats) : IEventConsumer<AccountDeleted>
{
    public Task HandleAsync(AccountDeleted integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        return chats.ForgetAccountAsync(integrationEvent.AccountId, integrationEvent.DeletedAt, cancellationToken);
    }
}
