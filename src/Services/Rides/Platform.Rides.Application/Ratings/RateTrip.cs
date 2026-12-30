using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Rides.Application.Trips;
using Platform.Rides.Domain.Ratings;
using Platform.Rides.Domain.Trips;

namespace Platform.Rides.Application.Ratings;

public sealed record TripRating(
    Guid TripId, TripPerson About, int? Stars, IReadOnlyList<string> Choices, DateTimeOffset Until, bool IsOpen, int LowStars, IReadOnlyList<RatingChoice> Offered);

public sealed record ReadTripRating(Guid Id) : IQuery<TripRating>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class RatingDesk(
    ITripStore trips, IRatingStore ratings, IRatingChoices choices, ISettings settings, ICurrentUser user, TimeProvider clock)
{
    public async Task<Result<Trip>> FindTripAsync(Guid id, CancellationToken cancellationToken) =>
        await trips.FindAsync(new TripId(id), cancellationToken) is { } trip
        && trip.FinishedAt() is not null
        && trip.OtherOf(user.AccountId!.Value) is { } other
        && other != Guid.Empty
            ? trip
            : new Error(TripErrorCodes.Unknown, ErrorKind.NotFound, "tripId");

    public async Task<TripRating> ShowAsync(Trip trip, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(trip);
        var values = await settings.ReadAsync(cancellationToken);
        var account = user.AccountId!.Value;
        var about = trip.CustomerId == account ? TripPerson.Rider : TripPerson.Customer;
        var given = (await ratings.ListOfTripAsync(trip.Id.Value, cancellationToken)).SingleOrDefault(rating => rating.ById == account);
        var until = Until(trip, values);
        return new TripRating(
            trip.Id.Value,
            about,
            given?.Stars,
            given?.Choices ?? [],
            until,
            given is null && clock.GetUtcNow() < until,
            values.WholeNumber(RideSettings.LowStars),
            [.. choices.All.Where(choice => choice.Fits(about))]);
    }

    public static DateTimeOffset Until(Trip trip, SettingValues values)
    {
        ArgumentNullException.ThrowIfNull(trip);
        ArgumentNullException.ThrowIfNull(values);
        return trip.FinishedAt()!.Value.AddDays(values.WholeNumber(RideSettings.RatingDays));
    }
}

public sealed class ReadTripRatingHandler(RatingDesk desk) : IRequestHandler<ReadTripRating, TripRating>
{
    public async Task<Result<TripRating>> HandleAsync(ReadTripRating request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var trip = await desk.FindTripAsync(request.Id, cancellationToken);
        return trip.Succeeded ? await desk.ShowAsync(trip.Value, cancellationToken) : Result.Failure<TripRating>(trip.Errors);
    }
}

public sealed record RateTrip(Guid TripId, int Stars, IReadOnlyList<string>? Choices) : ICommand<TripRating>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class RateTripValidator : AbstractValidator<RateTrip>
{
    public RateTripValidator() => RuleFor(request => request.Stars)
        .InclusiveBetween(Rating.FewestStars, Rating.MostStars).WithErrorCode(RequestErrorCodes.OutOfRange);
}

public sealed class RateTripHandler(
    RatingDesk desk, ITripStore trips, IRatingStore ratings, IRatingChoices choices, ISettings settings, ICurrentUser user, TimeProvider clock)
    : IRequestHandler<RateTrip, TripRating>
{
    private const double Tenths = 10;

    public async Task<Result<TripRating>> HandleAsync(RateTrip request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        await trips.LockAsync(request.TripId, cancellationToken);
        var found = await desk.FindTripAsync(request.TripId, cancellationToken);

        if (!found.Succeeded)
        {
            return Result.Failure<TripRating>(found.Errors);
        }

        var trip = found.Value;
        var account = user.AccountId!.Value;
        var keys = (request.Choices ?? []).Distinct().ToList();
        var earlier = await ratings.ListOfTripAsync(request.TripId, cancellationToken);

        if (earlier.SingleOrDefault(rating => rating.ById == account) is { } given)
        {
            return given.Says(request.Stars, keys)
                ? await desk.ShowAsync(trip, cancellationToken)
                : new Error(RatingErrorCodes.Given, ErrorKind.Conflict);
        }

        var values = await settings.ReadAsync(cancellationToken);
        var now = clock.GetUtcNow();
        var until = RatingDesk.Until(trip, values);

        if (now >= until)
        {
            return new Error(RatingErrorCodes.TooLate, ErrorKind.Conflict);
        }

        var chosen = choices.All.Where(choice => keys.Contains(choice.Key)).ToList();

        if (chosen.Count != keys.Count)
        {
            return new Error(RatingErrorCodes.WrongChoice, ErrorKind.Invalid, "choices");
        }

        var rule = new RatingRule(values.WholeNumber(RideSettings.LowStars), until);
        var made = Rating.Give(
            new RatingId(Guid.CreateVersion7()), trip, account, request.Stars, chosen, earlier.SingleOrDefault(), rule, now);

        if (!made.Succeeded)
        {
            return Result.Failure<TripRating>(made.Errors);
        }

        var rating = made.Value;

        if (request.Stars <= rule.LowStars && rating is { State: RatingState.Counted, NeedsLook: false })
        {
            var sum = await ratings.SumAsync(rating.AboutId, rating.About, until, cancellationToken);
            var average = ((sum.Average * sum.Count) + rating.Stars) / (sum.Count + 1);

            if (sum.Count + 1 >= values.WholeNumber(RideSettings.FewestRatings) && average * Tenths < values.WholeNumber(RideSettings.LookBelow))
            {
                rating.AskForLook();
            }
        }

        ratings.Add(rating);
        return (await desk.ShowAsync(trip, cancellationToken)) with { Stars = rating.Stars, Choices = rating.Choices, IsOpen = false };
    }
}
