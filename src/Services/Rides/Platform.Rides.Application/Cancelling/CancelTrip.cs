using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Rides.Application.Changes;
using Platform.Rides.Application.Fines;
using Platform.Rides.Application.Offers;
using Platform.Rides.Application.Trips;
using Platform.Rides.Contracts.Events;
using Platform.Rides.Domain.Cancelling;
using Platform.Rides.Domain.Offers;
using Platform.Rides.Domain.Trips;

namespace Platform.Rides.Application.Cancelling;

public sealed record ShownCancel(Guid Number, FineCause Cause, bool IsFinedSelf, bool IsFinedOther, long FinePaisa, DateTimeOffset GoodUntil, CancelEffect LeadsTo);

public sealed record AskCancel(Guid Id, CancelReason Reason) : ICommand<ShownCancel>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class AskCancelValidator : AbstractValidator<AskCancel>
{
    public AskCancelValidator() => RuleFor(request => request.Reason).IsInEnum().WithErrorCode(RequestErrorCodes.WrongFormat);
}

public sealed class AskCancelHandler(TripSteps steps, ITripStore trips, FineDesk fines, ISettings settings, TimeProvider clock)
    : IRequestHandler<AskCancel, ShownCancel>
{
    public async Task<Result<ShownCancel>> HandleAsync(AskCancel request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var values = await settings.ReadAsync(cancellationToken);

        if (await trips.FindAsync(new TripId(request.Id), cancellationToken) is not { } known)
        {
            return new Error(TripErrorCodes.Unknown, ErrorKind.NotFound, "id");
        }

        var rule = new CancelRule(
            values.WholeNumber(RideSettings.StandingMinutes),
            values.WholeNumber(RideSettings.LateMinutes),
            values.WholeNumber(RideSettings.MissingMinutes),
            values.WholeNumber(RideSettings.MostRiders),
            await fines.FineForAsync(known.CustomerId, cancellationToken),
            known.RiderId is { } rider ? await fines.FineForAsync(rider, cancellationToken) : 0);
        var now = clock.GetUtcNow();
        CancelAnswer? answer = null;
        var done = await steps.RunAsync(
            request.Id,
            (trip, account) => Task.FromResult(trip.AskCancel(account, request.Reason, rule, now + values.Seconds(RideSettings.CancelSeconds), now, out answer)),
            cancellationToken);

        if (!done.Succeeded || answer is not { } shown)
        {
            return Result.Failure<ShownCancel>(done.Errors);
        }

        var counts = shown.Verdict.Cause is FineCause.FreeTime or FineCause.OwnChoice;
        return new ShownCancel(
                shown.Number,
                shown.Verdict.Cause,
                shown.Verdict.Fined == shown.Person,
                shown.Verdict.Fined is { } fined && fined != shown.Person,
                shown.FinePaisa,
                shown.GoodUntil,
                counts ? await fines.ForeseeAsync(shown.Person == TripPerson.Customer ? known.CustomerId : known.RiderId!.Value, cancellationToken) : CancelEffect.Nothing);
    }
}

public sealed record CancelTrip(Guid Id, Guid Number) : ICommand<Unit>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class CancelTripHandler(
    TripSteps steps, FineDesk fines, IOfferStore offers, IChangeSignals signals, IEventPublisher publisher, ISettings settings, TimeProvider clock)
    : IRequestHandler<CancelTrip, Unit>
{
    public async Task<Result<Unit>> HandleAsync(CancelTrip request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var values = await settings.ReadAsync(cancellationToken);
        var now = clock.GetUtcNow();
        var done = await steps.RunAsync(
            request.Id,
            async (trip, account) =>
            {
                var known = trip.Cancels.Count;
                var cancelled = trip.Cancel(account, request.Number, now + values.Seconds(RideSettings.SearchSeconds), now);

                if (cancelled.Succeeded && trip.Cancels.Count > known)
                {
                    await fines.KeepAsync(trip, trip.Cancels[^1], cancellationToken);
                    await TellAsync(trip, trip.Cancels[^1], cancellationToken);

                    if (trip.State == TripState.Cancelled)
                    {
                        await fines.ReleaseAsync(trip, cancellationToken);
                    }
                }

                return cancelled;
            },
            cancellationToken);
        return done.Succeeded ? Unit.Value : Result.Failure<Unit>(done.Errors);
    }

    private async Task TellAsync(Trip trip, TripCancel cancel, CancellationToken cancellationToken)
    {
        if (await offers.FindWaitingAsync(trip.Id, cancellationToken) is { } waiting)
        {
            waiting.Close(OfferState.Withdrawn);
            await signals.TellAsync(waiting.RiderId, cancellationToken);
        }

        var key = trip.Id.Value.ToString();
        await signals.TellAsync(cancel.RiderId, cancellationToken);

        if (trip.State == TripState.Searching)
        {
            await publisher.PublishAsync(new TripRiderLeft(trip.Id.Value, trip.CustomerId, cancel.RiderId, cancel.At), key);
        }
        else
        {
            await publisher.PublishAsync(new TripCancelled(trip.Id.Value, trip.CustomerId, cancel.RiderId, cancel.At), key);
        }
    }
}

public sealed class ApproachNews(ITripStore trips, IChangeSignals signals)
{
    public async Task LearnAsync(Guid tripId, Guid riderId, ApproachState state, DateTimeOffset at, CancellationToken cancellationToken)
    {
        await trips.LockAsync(tripId, cancellationToken);

        if (await trips.FindAsync(new TripId(tripId), cancellationToken) is { } trip
            && trip.RiderId == riderId
            && trip.Learn(new Approach(state, at)))
        {
            await signals.TellAsync(trip.CustomerId, cancellationToken);
        }
    }
}
