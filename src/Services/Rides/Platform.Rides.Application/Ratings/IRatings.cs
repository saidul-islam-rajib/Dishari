using Platform.Rides.Domain.Ratings;
using Platform.Rides.Domain.Trips;

namespace Platform.Rides.Application.Ratings;

public interface IRatingChoices
{
    IReadOnlyList<RatingChoice> All { get; }
}

public sealed record PraiseCount(string Key, int Times);

public sealed record RatingSum(double Average, int Count);

public interface IRatingStore
{
    Task<Rating?> FindAsync(RatingId id, CancellationToken cancellationToken);

    Task<IReadOnlyList<Rating>> ListOfTripAsync(Guid tripId, CancellationToken cancellationToken);

    Task<RatingSum> SumAsync(Guid accountId, TripPerson person, DateTimeOffset now, CancellationToken cancellationToken);

    Task<IReadOnlyList<PraiseCount>> CountPraiseAsync(
        Guid accountId, TripPerson person, IReadOnlyCollection<string> praise, DateTimeOffset now, CancellationToken cancellationToken);

    Task<IReadOnlyList<Rating>> ListToLookAtAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<Rating>> ListLowAsync(Guid accountId, int lowStars, CancellationToken cancellationToken);

    void Add(Rating rating);

    Task ForgetAccountAsync(Guid accountId, CancellationToken cancellationToken);
}
