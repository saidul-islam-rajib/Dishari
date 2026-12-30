using FluentValidation;
using Platform.Application;
using Platform.Dangers;
using Platform.Domain;
using Platform.Rides.Application.Changes;
using Platform.Rides.Contracts.Events;
using Platform.Rides.Domain.Cancelling;
using Platform.Rides.Domain.Prices;
using Platform.Rides.Domain.Trips;

namespace Platform.Rides.Application.Trips;

public sealed record RiderTrip(
    Guid Id,
    TripState State,
    Guid CustomerId,
    string? Traveller,
    IReadOnlyList<TripStop> Stops,
    string Kind,
    PriceLevel Level,
    int PickupMetres,
    int Metres,
    int Seconds,
    long TotalPaisa,
    long FeePaisa,
    long EarnPaisa,
    long CollectPaisa,
    long ToPayPaisa,
    PayWay PayWay,
    bool IsQuiet,
    PickupWay Pickup,
    string? FindMe,
    DateTimeOffset? AcceptedAt,
    DateTimeOffset? ExpectedAt,
    DateTimeOffset? FreeUntil,
    ApproachState? Approach,
    DateTimeOffset? ArrivedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? RiderGotCashAt,
    ShownChange? Change,
    TripEnding? Ending,
    int WrongCodes,
    int Version);

public sealed record RiderTripAnswer(RiderTrip? Trip);

public sealed record ReadRiderTrip : IQuery<RiderTripAnswer>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class ReadRiderTripHandler(ITripStore trips, TripWriter writer, ICurrentUser user)
    : IRequestHandler<ReadRiderTrip, RiderTripAnswer>
{
    public async Task<Result<RiderTripAnswer>> HandleAsync(ReadRiderTrip request, CancellationToken cancellationToken) =>
        new RiderTripAnswer(await trips.FindOfRiderAsync(user.AccountId!.Value, cancellationToken) is { } trip
            ? writer.ForRider(trip)
            : null);
}

public sealed record ArriveAtPickup(Guid Id, DateTimeOffset? At) : ICommand<RiderTrip>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class ArriveAtPickupHandler(TripSteps steps) : IRequestHandler<ArriveAtPickup, RiderTrip>
{
    public Task<Result<RiderTrip>> HandleAsync(ArriveAtPickup request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return steps.AsRiderAsync(request.Id, trip => Task.FromResult(trip.Arrive(steps.When(trip, request.At))), cancellationToken);
    }
}

public sealed record StartTrip(Guid Id, string? Code, DateTimeOffset? At) : ICommand<RiderTrip>, IKeepsChangesOnFailure
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class StartTripValidator : AbstractValidator<StartTrip>
{
    private const int LongestCode = 12;

    public StartTripValidator() => RuleFor(request => request.Code).Cascade(CascadeMode.Stop)
        .NotEmpty().WithErrorCode(RequestErrorCodes.Required)
        .MaximumLength(LongestCode).WithErrorCode(RequestErrorCodes.TooLong);
}

public sealed class StartTripHandler(TripSteps steps, IPersonalData personalData, IEventPublisher publisher, ISettings settings)
    : IRequestHandler<StartTrip, RiderTrip>
{
    public async Task<Result<RiderTrip>> HandleAsync(StartTrip request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var values = await settings.ReadAsync(cancellationToken);
        var waiting = new WaitingRule(
            values.WholeNumber(RideSettings.FreeWaitMinutes),
            values.WholeNumber(RideSettings.LongestWaitMinutes),
            values.WholeNumber(RideSettings.WaitMinutePaisa));
        return await steps.AsRiderAsync(
            request.Id,
            async trip =>
            {
                var at = steps.When(trip, request.At);
                var before = trip.State;
                var isRight = CodeNumbers.AreEqual(personalData.Reveal(trip.CodeContent), request.Code!);
                var started = trip.Start(isRight, values.WholeNumber(RideSettings.CodeTries), waiting, at);

                if (started.Succeeded && before != trip.State)
                {
                    trip.KeepCode(personalData.Protect(CodeNumbers.Create(values.WholeNumber(RideSettings.CodeDigits))));
                    await publisher.PublishAsync(new TripStarted(trip.Id.Value, trip.CustomerId, trip.RiderId!.Value, at), trip.Id.Value.ToString());
                }

                return started;
            },
            cancellationToken);
    }
}

public sealed record FinishTrip(Guid Id, Place Place, DateTimeOffset? At) : ICommand<RiderTrip>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class FinishTripValidator : AbstractValidator<FinishTrip>
{
    public FinishTripValidator() => RuleFor(request => request.Place).Must(place => place?.IsReal == true).WithErrorCode(RequestErrorCodes.OutOfRange);
}

public sealed class FinishTripHandler(TripSteps steps, ISettings settings) : IRequestHandler<FinishTrip, RiderTrip>
{
    public async Task<Result<RiderTrip>> HandleAsync(FinishTrip request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var reach = (await settings.ReadAsync(cancellationToken)).WholeNumber(RideSettings.GoalReachMetres);
        return await steps.AsRiderAsync(
            request.Id,
            trip => steps.EndAsync(trip, () => trip.Finish(request.Place, reach, steps.When(trip, request.At)), cancellationToken),
            cancellationToken);
    }
}

public sealed record EndTripEarly(Guid Id, EndReason Reason, Place Place, string? Code, DateTimeOffset? At)
    : ICommand<RiderTrip>, IKeepsChangesOnFailure
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class EndTripEarlyValidator : AbstractValidator<EndTripEarly>
{
    private const int LongestCode = 12;

    public EndTripEarlyValidator()
    {
        RuleFor(request => request.Place).Must(place => place?.IsReal == true).WithErrorCode(RequestErrorCodes.OutOfRange);
        RuleFor(request => request.Reason).Must(reason => reason != EndReason.Arrived && Enum.IsDefined(reason))
            .WithErrorCode(RequestErrorCodes.WrongFormat);
        RuleFor(request => request.Code).MaximumLength(LongestCode).WithErrorCode(RequestErrorCodes.TooLong);
    }
}

public sealed class EndTripEarlyHandler(TripSteps steps, IPersonalData personalData, ISettings settings)
    : IRequestHandler<EndTripEarly, RiderTrip>
{
    public async Task<Result<RiderTrip>> HandleAsync(EndTripEarly request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var tries = (await settings.ReadAsync(cancellationToken)).WholeNumber(RideSettings.CodeTries);
        return await steps.AsRiderAsync(
            request.Id,
            trip => steps.EndAsync(
                trip,
                () => trip.CheckEndCode(
                    request.Reason,
                    request.Code is { Length: > 0 } code ? CodeNumbers.AreEqual(personalData.Reveal(trip.CodeContent), code) : null,
                    tries) is { } wrong
                    ? wrong
                    : trip.EndEarly(request.Reason, TripPerson.Rider, request.Place, steps.When(trip, request.At)),
                cancellationToken),
            cancellationToken);
    }
}

public sealed record EndOwnTrip(Guid Id, EndReason Reason, Place Place, DateTimeOffset? At) : ICommand<CustomerTrip>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class EndOwnTripValidator : AbstractValidator<EndOwnTrip>
{
    public EndOwnTripValidator()
    {
        RuleFor(request => request.Place).Must(place => place?.IsReal == true).WithErrorCode(RequestErrorCodes.OutOfRange);
        RuleFor(request => request.Reason).Must(reason => reason != EndReason.Arrived && Enum.IsDefined(reason))
            .WithErrorCode(RequestErrorCodes.WrongFormat);
    }
}

public sealed class EndOwnTripHandler(TripSteps steps) : IRequestHandler<EndOwnTrip, CustomerTrip>
{
    public Task<Result<CustomerTrip>> HandleAsync(EndOwnTrip request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return steps.AsCustomerAsync(
            request.Id,
            trip => steps.EndAsync(
                trip,
                () => trip.EndEarly(request.Reason, TripPerson.Customer, request.Place, steps.When(trip, request.At)),
                cancellationToken),
            cancellationToken);
    }
}

public sealed record ConfirmCash(Guid Id) : ICommand<Unit>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class ConfirmCashHandler(TripSteps steps, TimeProvider clock) : IRequestHandler<ConfirmCash, Unit>
{
    public async Task<Result<Unit>> HandleAsync(ConfirmCash request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var done = await steps.RunAsync(
            request.Id, (trip, account) => Task.FromResult(trip.ConfirmCash(account, clock.GetUtcNow())), cancellationToken);
        return done.Succeeded ? Unit.Value : Result.Failure<Unit>(done.Errors);
    }
}
