using Platform.Domain;
using Platform.Rides.Domain.Trips;

namespace Platform.Rides.Domain.Ratings;

public readonly record struct RatingId(Guid Value) : IEntityId<RatingId>
{
    public static RatingId From(Guid value) => new(value);
}

public enum RatingState
{
    Counted,
    NotTheirFault,
    Waiting,
    LeftOut,
}

public sealed record RatingRule(int LowStars, DateTimeOffset HiddenUntil);

public sealed class Rating : AggregateRoot<RatingId>
{
    public const int FewestStars = 1;
    public const int MostStars = 5;

    private Rating(RatingId id, Guid tripId, Guid byId, Guid aboutId, TripPerson about, int stars, string[] choices, DateTimeOffset at)
        : base(id) => (TripId, ById, AboutId, About, Stars, Choices, At) = (tripId, byId, aboutId, about, stars, choices, at);

    private Rating()
    {
    }

    public Guid TripId { get; private set; }

    public Guid? ById { get; private set; }

    public Guid AboutId { get; private set; }

    public TripPerson About { get; private set; }

    public int Stars { get; private set; }

    public string[] Choices { get; private set; } = [];

    public RatingState State { get; private set; }

    public bool NeedsLook { get; private set; }

    public DateTimeOffset At { get; private set; }

    public DateTimeOffset ShowsAt { get; private set; }

    public int Version { get; private set; } = 1;

    public static Result<Rating> Give(
        RatingId id, Trip trip, Guid by, int stars, IReadOnlyCollection<RatingChoice> choices, Rating? other, RatingRule rule, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(trip);
        ArgumentNullException.ThrowIfNull(choices);
        ArgumentNullException.ThrowIfNull(rule);
        var about = trip.CustomerId == by ? TripPerson.Rider : TripPerson.Customer;
        var isLow = stars <= rule.LowStars;

        if (choices.Any(choice => !choice.Fits(about)))
        {
            return new Error(RatingErrorCodes.WrongChoice, ErrorKind.Invalid, "choices");
        }

        if (isLow && choices.All(choice => choice.IsPraise))
        {
            return new Error(RatingErrorCodes.ReasonNeeded, ErrorKind.Invalid, "choices");
        }

        var rating = new Rating(id, trip.Id.Value, by, trip.OtherOf(by)!.Value, about, stars, [.. choices.Select(choice => choice.Key)], now)
        {
            ShowsAt = other is null ? rule.HiddenUntil : now,
        };

        if (isLow)
        {
            var isAnswer = other is not null && other.Stars <= rule.LowStars;
            var isTheirs = choices.Any(choice => choice.IsTheirFault);
            rating.State = !isTheirs ? RatingState.NotTheirFault : isAnswer ? RatingState.Waiting : RatingState.Counted;
            rating.NeedsLook = isTheirs && (isAnswer || choices.Any(choice => choice.IsAboutSafety));
        }

        other?.Show(now);
        return rating;
    }

    public bool Says(int stars, IReadOnlyCollection<string> choices) => Stars == stars && Choices.ToHashSet().SetEquals(choices);

    public void AskForLook()
    {
        NeedsLook = true;
        Version++;
    }

    public void Decide(bool counts)
    {
        State = counts ? RatingState.Counted : RatingState.LeftOut;
        NeedsLook = false;
        Version++;
    }

    private void Show(DateTimeOffset now)
    {
        ShowsAt = now;
        Version++;
    }
}

public static class RatingErrorCodes
{
    public const string TooLate = "ratings.too_late";
    public const string Given = "ratings.given";
    public const string ReasonNeeded = "ratings.reason_needed";
    public const string WrongChoice = "ratings.wrong_choice";
    public const string Unknown = "ratings.unknown";
    public const string OwnCase = "ratings.own_case";
}
