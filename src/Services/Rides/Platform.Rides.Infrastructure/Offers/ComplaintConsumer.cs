using Platform.Application;
using Platform.Rides.Application.Offers;
using Platform.Support.Contracts.Events;

namespace Platform.Rides.Infrastructure.Offers;

public sealed class ComplaintConsumer(ComplaintNews news) : IEventConsumer<RideComplaintMade>
{
    public Task HandleAsync(RideComplaintMade integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        return integrationEvent.IsSerious
            ? news.KeepApartAsync(integrationEvent.TripId, integrationEvent.AccountId, cancellationToken)
            : Task.CompletedTask;
    }
}
