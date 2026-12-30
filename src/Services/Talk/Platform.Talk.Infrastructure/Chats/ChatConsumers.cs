using Platform.Accounts.Contracts.Events;
using Platform.Application;
using Platform.Rides.Contracts.Events;
using Platform.Talk.Application.Chats;

namespace Platform.Talk.Infrastructure.Chats;

public sealed class TripAcceptedConsumer(ChatNews news) : IEventConsumer<TripAccepted>
{
    public Task HandleAsync(TripAccepted integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        return news.BeginAsync(
            new ChatRide(integrationEvent.TripId, integrationEvent.CustomerId, integrationEvent.RiderId), integrationEvent.At, cancellationToken);
    }
}

public sealed class TripRiderLeftConsumer(ChatNews news) : IEventConsumer<TripRiderLeft>
{
    public Task HandleAsync(TripRiderLeft integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        return news.EndAsync(
            new ChatRide(integrationEvent.TripId, integrationEvent.CustomerId, integrationEvent.RiderId), integrationEvent.At, cancellationToken);
    }
}

public sealed class TripFinishedConsumer(ChatNews news) : IEventConsumer<TripFinished>
{
    public Task HandleAsync(TripFinished integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        return news.EndAsync(
            new ChatRide(integrationEvent.TripId, integrationEvent.CustomerId, integrationEvent.RiderId), integrationEvent.At, cancellationToken);
    }
}

public sealed class TripCancelledConsumer(ChatNews news) : IEventConsumer<TripCancelled>
{
    public Task HandleAsync(TripCancelled integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        return news.EndAsync(
            new ChatRide(integrationEvent.TripId, integrationEvent.CustomerId, integrationEvent.RiderId), integrationEvent.At, cancellationToken);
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
