using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Rides.Application.Changes;
using Platform.Rides.Application.Offers;
using Platform.Rides.Application.Prices;
using Platform.Rides.Contracts.Events;
using Platform.Rides.Domain.Offers;
using Platform.Rides.Domain.Prices;
using Platform.Rides.Domain.Trips;

namespace Platform.Rides.Application.Trips;

public sealed record ShownChange(
    Guid QuoteId, ChangeState State, IReadOnlyList<TripStop> Stops, int Metres, int Seconds, long TotalPaisa, long EarnPaisa, DateTimeOffset EndsAt);

public sealed record AskChange(Guid Id, Guid QuoteId, IReadOnlyList<string?>? StopNames) : ICommand<CustomerTrip>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class AskChangeValidator : AbstractValidator<AskChange>
{
    public AskChangeValidator() =>
        RuleForEach(request => request.StopNames).MaximumLength(BookTripValidator.LongestName).WithErrorCode(RequestErrorCodes.TooLong);
}

public sealed class AskChangeHandler(
    TripSteps steps,
    ITripStore trips,
    IQuoteStore quotes,
    IOfferStore offers,
    IChangeSignals signals,
    IEventPublisher publisher,
    ISettings settings,
    TimeProvider clock) : IRequestHandler<AskChange, CustomerTrip>
{
    public async Task<Result<CustomerTrip>> HandleAsync(AskChange request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var values = await settings.ReadAsync(cancellationToken);
        var rule = new ChangeRule(
            values.WholeNumber(RideSettings.MostChanges),
            values.WholeNumber(RideSettings.SamePickupMetres),
            values.Seconds(RideSettings.ChangeSeconds));
        return await steps.AsCustomerAsync(request.Id, trip => AskAsync(trip, request, rule, cancellationToken), cancellationToken);
    }

    private async Task<Result<Unit>> AskAsync(Trip trip, AskChange request, ChangeRule rule, CancellationToken cancellationToken)
    {
        if (trip.QuoteId == request.QuoteId || trip.Change?.QuoteId == request.QuoteId)
        {
            return Unit.Value;
        }

        var now = clock.GetUtcNow();
        var quote = await quotes.FindAsync(new QuoteId(request.QuoteId), cancellationToken);
        var choice = quote?.Content.Choices.FirstOrDefault(one => one.Kind == trip.Plan.Kind && one.Level == trip.Plan.Level);

        if (quote is null || quote.AccountId != trip.CustomerId || choice is null)
        {
            return new Error(TripErrorCodes.UnknownPrice, ErrorKind.NotFound, "quoteId");
        }

        if (!quote.IsGoodAt(now) || await trips.IsQuoteUsedAsync(request.QuoteId, cancellationToken))
        {
            return new Error(TripErrorCodes.OldPrice, ErrorKind.Conflict);
        }

        var isSearching = trip.State == TripState.Searching;
        var asked = trip.AskChange(new TripChange(request.QuoteId, quote.PlanFor(choice, request.StopNames), now, now + rule.AnswerWithin), rule, now);

        if (asked.Succeeded && isSearching)
        {
            if (await offers.FindWaitingAsync(trip.Id, cancellationToken) is { } waiting)
            {
                waiting.Close(OfferState.Withdrawn);
                await signals.TellAsync(waiting.RiderId, cancellationToken);
            }

            await publisher.PublishAsync(new TripRouteChanged(trip.Id.Value, trip.CustomerId, trip.RiderId, now), trip.Id.Value.ToString());
        }

        return asked;
    }
}

public sealed record DropChange(Guid Id) : ICommand<CustomerTrip>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class DropChangeHandler(TripSteps steps) : IRequestHandler<DropChange, CustomerTrip>
{
    public Task<Result<CustomerTrip>> HandleAsync(DropChange request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return steps.AsCustomerAsync(
            request.Id,
            trip =>
            {
                trip.DropChange();
                return Task.FromResult(Result.Success(Unit.Value));
            },
            cancellationToken);
    }
}

public sealed record AnswerChange(Guid Id, Guid QuoteId, bool Accepts) : ICommand<RiderTrip>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class AnswerChangeHandler(TripSteps steps, IEventPublisher publisher, ISettings settings, TimeProvider clock)
    : IRequestHandler<AnswerChange, RiderTrip>
{
    public async Task<Result<RiderTrip>> HandleAsync(AnswerChange request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var near = (await settings.ReadAsync(cancellationToken)).WholeNumber(RideSettings.SamePickupMetres);
        return await steps.AsRiderAsync(
            request.Id,
            async trip =>
            {
                var now = clock.GetUtcNow();
                var before = trip.QuoteId;
                var answered = trip.AnswerChange(request.QuoteId, request.Accepts, near, now);

                if (answered.Succeeded && before != trip.QuoteId)
                {
                    await publisher.PublishAsync(new TripRouteChanged(trip.Id.Value, trip.CustomerId, trip.RiderId, now), trip.Id.Value.ToString());
                }

                return answered;
            },
            cancellationToken);
    }
}

internal static class QuotePlans
{
    public static TripPlan PlanFor(this Quote quote, QuoteChoice choice, IReadOnlyList<string?>? names) => new(
        [.. quote.Content.Stops.Select((stop, index) => new TripStop(stop, names?.ElementAtOrDefault(index)?.Trim()))],
        choice.Kind,
        choice.Level,
        choice.AreaId,
        quote.Content.Routes.First(one => one.User == choice.User).Ways[0],
        choice.User,
        choice.Price,
        choice.FeePaisa,
        choice.WaitMinutes);
}
