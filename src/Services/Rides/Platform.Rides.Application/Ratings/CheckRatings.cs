using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Rides.Application.Access;
using Platform.Rides.Domain.Ratings;
using Platform.Rides.Domain.Trips;

namespace Platform.Rides.Application.Ratings;

public sealed record TeamRating(
    Guid Id,
    Guid TripId,
    Guid? ById,
    Guid AboutId,
    TripPerson About,
    int Stars,
    IReadOnlyList<string> Choices,
    RatingState State,
    bool NeedsLook,
    DateTimeOffset At,
    int Version)
{
    public static TeamRating Of(Rating rating)
    {
        ArgumentNullException.ThrowIfNull(rating);
        return new TeamRating(
            rating.Id.Value,
            rating.TripId,
            rating.ById,
            rating.AboutId,
            rating.About,
            rating.Stars,
            rating.Choices,
            rating.State,
            rating.NeedsLook,
            rating.At,
            rating.Version);
    }
}

public sealed record ListRatings(Guid? AccountId) : IQuery<IReadOnlyList<TeamRating>>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.CheckRatings);
}

public sealed class ListRatingsHandler(IRatingStore store, ISettings settings) : IRequestHandler<ListRatings, IReadOnlyList<TeamRating>>
{
    public async Task<Result<IReadOnlyList<TeamRating>>> HandleAsync(ListRatings request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var found = request.AccountId is { } account
            ? await store.ListLowAsync(account, (await settings.ReadAsync(cancellationToken)).WholeNumber(RideSettings.LowStars), cancellationToken)
            : await store.ListToLookAtAsync(cancellationToken);
        return Result.Success<IReadOnlyList<TeamRating>>([.. found.Select(TeamRating.Of)]);
    }
}

public sealed record DecideRating(Guid Id, bool Counts, string? Reason, int Version) : ICommand<TeamRating>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.CheckRatings);

    public AuditSubject Audit => new(Counts ? "ride_ratings.keep" : "ride_ratings.leave_out", Id.ToString(), Reason);
}

public sealed class DecideRatingValidator : AbstractValidator<DecideRating>
{
    private const int LongestReason = 500;

    public DecideRatingValidator() => RuleFor(request => request.Reason).Cascade(CascadeMode.Stop)
        .NotEmpty().WithErrorCode(RequestErrorCodes.Required)
        .MaximumLength(LongestReason).WithErrorCode(RequestErrorCodes.TooLong);
}

public sealed class DecideRatingHandler(IRatingStore store, ICurrentUser user) : IRequestHandler<DecideRating, TeamRating>
{
    public async Task<Result<TeamRating>> HandleAsync(DecideRating request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (await store.FindAsync(new RatingId(request.Id), cancellationToken) is not { } rating)
        {
            return new Error(RatingErrorCodes.Unknown, ErrorKind.NotFound, "id");
        }

        if (user.AccountId == rating.AboutId || user.AccountId == rating.ById)
        {
            return new Error(RatingErrorCodes.OwnCase, ErrorKind.Forbidden);
        }

        if (rating.Version != request.Version)
        {
            return new Error(RequestErrorCodes.ChangedMeanwhile, ErrorKind.Conflict);
        }

        rating.Decide(request.Counts);
        return TeamRating.Of(rating);
    }
}
