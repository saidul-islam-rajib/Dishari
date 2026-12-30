using Platform.Application;
using Platform.Domain;
using Platform.Rides.Application.Changes;
using Platform.Rides.Application.Offers;
using Platform.Rides.Contracts.Events;
using Platform.Rides.Domain.Offers;
using Platform.Rides.Domain.Trips;

namespace Platform.Rides.Application.Trips;

public sealed record TakeAnotherRider(Guid Id) : ICommand<CustomerTrip>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class TakeAnotherRiderHandler(
    TripSteps steps, IOfferStore offers, IChangeSignals signals, IEventPublisher publisher, ISettings settings, TimeProvider clock)
    : IRequestHandler<TakeAnotherRider, CustomerTrip>
{
    public async Task<Result<CustomerTrip>> HandleAsync(TakeAnotherRider request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var values = await settings.ReadAsync(cancellationToken);
        var now = clock.GetUtcNow();
        return await steps.AsCustomerAsync(
            request.Id,
            async trip =>
            {
                var (rider, quote) = (trip.RiderId, trip.QuoteId);
                var left = trip.LookAgain(
                    new AgainRule(values.WholeNumber(RideSettings.AnotherRiderMinutes), values.WholeNumber(RideSettings.MostRiders)),
                    now + values.Seconds(RideSettings.SearchSeconds),
                    now);

                if (left.Succeeded && rider is { } gone)
                {
                    if (await offers.FindWaitingAsync(trip.Id, cancellationToken) is { } waiting)
                    {
                        waiting.Close(OfferState.Withdrawn);
                        await signals.TellAsync(waiting.RiderId, cancellationToken);
                    }

                    await publisher.PublishAsync(new TripRiderLeft(trip.Id.Value, trip.CustomerId, gone, now), trip.Id.Value.ToString());
                    await signals.TellAsync(gone, cancellationToken);
                }

                if (left.Succeeded && quote != trip.QuoteId)
                {
                    await publisher.PublishAsync(new TripRouteChanged(trip.Id.Value, trip.CustomerId, null, now), trip.Id.Value.ToString());
                }

                return left;
            },
            cancellationToken);
    }
}

public sealed record RenewTripCode(Guid Id) : ICommand<CustomerTrip>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class RenewTripCodeHandler(TripSteps steps, IPersonalData personalData, ISettings settings)
    : IRequestHandler<RenewTripCode, CustomerTrip>
{
    public async Task<Result<CustomerTrip>> HandleAsync(RenewTripCode request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var values = await settings.ReadAsync(cancellationToken);
        return await steps.AsCustomerAsync(
            request.Id,
            trip => Task.FromResult(trip.RenewCode(
                personalData.Protect(CodeNumbers.Create(values.WholeNumber(RideSettings.CodeDigits))),
                values.WholeNumber(RideSettings.MostNewCodes))),
            cancellationToken);
    }
}
