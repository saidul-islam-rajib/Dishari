using FluentValidation;
using Platform.Application;
using Platform.Contacts;
using Platform.Dangers;
using Platform.Domain;
using Platform.Rides.Application.Areas;
using Platform.Rides.Application.Changes;
using Platform.Rides.Application.Fines;
using Platform.Rides.Application.Offers;
using Platform.Rides.Application.Prices;
using Platform.Rides.Domain.Fines;
using Platform.Rides.Domain.Offers;
using Platform.Rides.Domain.Prices;
using Platform.Rides.Domain.Trips;

namespace Platform.Rides.Application.Trips;

public sealed record OtherTraveller(string? Name, string? Number);

public sealed record BookTrip : ICommand<CustomerTrip>
{
    public static AccessRule Access => AccessRule.SignedIn;

    public Guid Id { get; init; }

    public Guid QuoteId { get; init; }

    public string? Choice { get; init; }

    public IReadOnlyList<string?>? StopNames { get; init; }

    public OtherTraveller? Traveller { get; init; }

    public TripWishes? Wishes { get; init; }

    public PayWay PayWay { get; init; }

    public string? RiderCode { get; init; }
}

public sealed class BookTripValidator : AbstractValidator<BookTrip>
{
    internal const int LongestName = 200;
    private const int LongestPersonName = 60;
    private const int LongestHint = 100;
    private const int LongestCode = 20;

    public BookTripValidator()
    {
        RuleFor(request => request.Id).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.QuoteId).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.Choice).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.PayWay).IsInEnum().WithErrorCode(RequestErrorCodes.WrongFormat);
        RuleFor(request => request.RiderCode).MaximumLength(LongestCode).WithErrorCode(RequestErrorCodes.TooLong);
        RuleForEach(request => request.StopNames).MaximumLength(LongestName).WithErrorCode(RequestErrorCodes.TooLong);
        RuleFor(request => request.Wishes!.FindMe).MaximumLength(LongestHint)
            .When(request => request.Wishes is not null).WithErrorCode(RequestErrorCodes.TooLong);
        RuleFor(request => request.Wishes!.Pickup).IsInEnum()
            .When(request => request.Wishes is not null).WithErrorCode(RequestErrorCodes.WrongFormat);
        When(request => request.Traveller is not null, () =>
        {
            RuleFor(request => request.Traveller!.Name).Cascade(CascadeMode.Stop)
                .NotEmpty().WithErrorCode(RequestErrorCodes.Required)
                .MaximumLength(LongestPersonName).WithErrorCode(RequestErrorCodes.TooLong);
            RuleFor(request => request.Traveller!.Number).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
        });
    }
}

public sealed class BookTripHandler(
    ITripStore trips,
    IQuoteStore quotes,
    BookingGate gate,
    StreetMeeting street,
    FineDesk fines,
    TripWriter writer,
    IPhoneNumberReader numbers,
    IPersonalData personalData,
    ISettings settings,
    ICurrentUser user,
    TimeProvider clock) : IRequestHandler<BookTrip, CustomerTrip>
{
    public async Task<Result<CustomerTrip>> HandleAsync(BookTrip request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var account = user.AccountId!.Value;
        var id = new TripId(request.Id);
        await trips.LockAsync(account, cancellationToken);

        if (await trips.FindAsync(id, cancellationToken) is { } known)
        {
            return known.CustomerId == account
                ? writer.ForCustomer(known)
                : new Error(RequestErrorCodes.ChangedMeanwhile, ErrorKind.Conflict);
        }

        var now = clock.GetUtcNow();
        var quote = await quotes.FindAsync(new QuoteId(request.QuoteId), cancellationToken);

        if (quote is null || quote.AccountId != account || quote.Find(request.Choice!) is not { } choice)
        {
            return new Error(TripErrorCodes.UnknownPrice, ErrorKind.NotFound, "quoteId");
        }

        if (!quote.IsGoodAt(now) || await trips.IsQuoteUsedAsync(request.QuoteId, cancellationToken))
        {
            return new Error(TripErrorCodes.OldPrice, ErrorKind.Conflict);
        }

        var values = await settings.ReadAsync(cancellationToken);
        var traveller = ReadTraveller(request.Traveller, values);

        if (!traveller.Succeeded)
        {
            return Result.Failure<CustomerTrip>(traveller.Errors);
        }

        if (await gate.FindProblemAsync(new BookingAsk(account, choice, quote.Content.Stops[0], request.PayWay, request.Traveller is not null), cancellationToken) is { } problem)
        {
            return problem;
        }

        var wishes = request.Wishes ?? new TripWishes();
        var search = values.Seconds(RideSettings.SearchSeconds) + TimeSpan.FromMinutes(choice.WaitMinutes);
        var trip = new Trip(id, new NewTrip(
            account,
            request.QuoteId,
            quote.PlanFor(choice, request.StopNames),
            wishes with { FindMe = string.IsNullOrWhiteSpace(wishes.FindMe) ? null : wishes.FindMe.Trim() },
            request.PayWay,
            traveller.Value.Found,
            personalData.Protect(CodeNumbers.Create(values.WholeNumber(RideSettings.CodeDigits))),
            now,
            now + (wishes.KeepsLooking ? TimeSpan.FromMinutes(values.WholeNumber(RideSettings.KeepLookingMinutes)) : search)));

        if (!string.IsNullOrWhiteSpace(request.RiderCode)
            && await street.MeetAsync(trip, request.RiderCode, cancellationToken) is { } unmet)
        {
            return unmet;
        }

        await fines.PutOnAsync(trip, quote.Content.Extras, cancellationToken);
        trips.Add(trip);
        return writer.ForCustomer(trip);
    }

    private Result<TravellerAnswer> ReadTraveller(OtherTraveller? traveller, SettingValues values)
    {
        if (traveller is null)
        {
            return new TravellerAnswer(null);
        }

        var number = numbers.Read(traveller.Number, values.List(RideSettings.Countries));
        return number.Succeeded
            ? new TravellerAnswer(new Traveller(personalData.Protect(traveller.Name!.Trim()), personalData.Protect(number.Value.Value)))
            : Result.Failure<TravellerAnswer>(number.Errors);
    }

    private sealed record TravellerAnswer(Traveller? Found);
}

public sealed record BookingAsk(Guid AccountId, QuoteChoice Choice, Place Pickup, PayWay PayWay, bool IsForOther);

public sealed class BookingGate(
    ITripStore trips, FineDesk fines, RideDoor door, ISettings settings, ICurrentUser user, LocalCalendar calendar, TimeProvider clock)
{
    public async Task<Error?> FindProblemAsync(BookingAsk ask, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(ask);

        if (user.PhoneNumber is null)
        {
            return new Error(TripErrorCodes.NumberNeeded, ErrorKind.Forbidden);
        }

        if (await fines.FindPauseEndAsync(ask.AccountId, cancellationToken) is not null)
        {
            return new Error(FineErrorCodes.Paused, ErrorKind.Forbidden);
        }

        var values = await settings.ReadAsync(cancellationToken);

        if (ask.PayWay == PayWay.Online && !values.Switch(RideSettings.OnlinePayIsOn))
        {
            return new Error(TripErrorCodes.OnlineOff, ErrorKind.Invalid, "payWay");
        }

        if (!(await door.LookAsync([ask.Choice.Kind], ask.Pickup, cancellationToken))[ask.Choice.Kind].IsOpen)
        {
            return new Error(TripErrorCodes.Closed, ErrorKind.Conflict);
        }

        var open = await trips.ListOpenAsync(ask.AccountId, cancellationToken);

        if (!ask.IsForOther && open.Any(trip => trip.Traveller is null))
        {
            return new Error(TripErrorCodes.OpenTrip, ErrorKind.Conflict);
        }

        if (open.Count >= values.WholeNumber(RideSettings.MostOpenTrips))
        {
            return new Error(TripErrorCodes.TooManyTrips, ErrorKind.Conflict);
        }

        return ask.PayWay == PayWay.Cash && await NeedsCheckAsync(ask, cancellationToken)
            ? new Error(TripErrorCodes.CheckNeeded, ErrorKind.Forbidden)
            : null;
    }

    private async Task<bool> NeedsCheckAsync(BookingAsk ask, CancellationToken cancellationToken)
    {
        var customer = await trips.FindCustomerAsync(ask.AccountId, cancellationToken);
        var time = TimeOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), calendar.Zone).DateTime);
        return customer?.IsChecked != true
            && (await trips.ListCasesAsync(cancellationToken)).Any(one => one.Fits(time, ask.Choice.Price.Total(), customer?.Rides ?? 0));
    }
}

public sealed record StopSearch(Guid Id) : ICommand<CustomerTrip>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class StopSearchHandler(
    ITripStore trips, FineDesk fines, IOfferStore offers, IChangeSignals signals, TripWriter writer, ICurrentUser user, TimeProvider clock)
    : IRequestHandler<StopSearch, CustomerTrip>
{
    public async Task<Result<CustomerTrip>> HandleAsync(StopSearch request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        await trips.LockAsync(request.Id, cancellationToken);

        if (await trips.FindAsync(new TripId(request.Id), cancellationToken) is not { } trip || trip.CustomerId != user.AccountId)
        {
            return new Error(TripErrorCodes.Unknown, ErrorKind.NotFound, "id");
        }

        if (trip.State == TripState.Cancelled)
        {
            return writer.ForCustomer(trip);
        }

        var stopped = trip.StopSearch(clock.GetUtcNow());

        if (!stopped.Succeeded)
        {
            return Result.Failure<CustomerTrip>(stopped.Errors);
        }

        await fines.ReleaseAsync(trip, cancellationToken);

        if (await offers.FindWaitingAsync(trip.Id, cancellationToken) is { } waiting)
        {
            waiting.Close(OfferState.Withdrawn);
            await signals.TellAsync(waiting.RiderId, cancellationToken);
        }

        return writer.ForCustomer(trip);
    }
}

public sealed class CustomerNews(ITripStore trips)
{
    public async Task LearnAsync(Guid accountId, bool isChecked, bool? isWoman, int version, CancellationToken cancellationToken)
    {
        await trips.LockAsync(accountId, cancellationToken);
        var customer = await trips.FindCustomerAsync(accountId, cancellationToken);

        if (customer is null)
        {
            customer = new Customer(new CustomerId(accountId));
            trips.Add(customer);
        }

        customer.Learn(isChecked, isWoman, version);
    }
}
