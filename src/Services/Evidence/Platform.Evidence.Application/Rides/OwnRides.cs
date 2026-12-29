using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Evidence.Application.Access;
using Platform.Evidence.Domain.Rides;

namespace Platform.Evidence.Application.Rides;

public sealed record RideView(Guid Id, DateTimeOffset StartedAt, DateTimeOffset EndedAt);

public sealed record RideRoute(
    Guid Id, DateTimeOffset StartedAt, DateTimeOffset EndedAt, IReadOnlyList<TrackPoint> Points, IReadOnlyList<FeltBump> Bumps);

public sealed record ListOwnRides(Guid? After, int? Size) : IQuery<Page<RideView>>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.RecordRides);
}

public sealed class ListOwnRidesValidator : AbstractValidator<ListOwnRides>
{
    public ListOwnRidesValidator() => RuleFor(request => request.Size).IsPageSize();
}

public sealed class ListOwnRidesHandler(IRideStore rides, ICurrentUser user) : IRequestHandler<ListOwnRides, Page<RideView>>
{
    public async Task<Result<Page<RideView>>> HandleAsync(ListOwnRides request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var size = request.Size ?? PageSize.Default;
        return (await rides.ListOfAsync(user.AccountId!.Value, request.After, size + 1, cancellationToken)).ToPage(size);
    }
}

public sealed record ReadOwnRide(Guid Id) : IQuery<RideRoute>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.RecordRides);
}

public sealed class ReadOwnRideHandler(IRideStore rides, ICurrentUser user) : IRequestHandler<ReadOwnRide, RideRoute>
{
    public async Task<Result<RideRoute>> HandleAsync(ReadOwnRide request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return await rides.FindAsync(new RideId(request.Id), cancellationToken) is { } ride && ride.CollectorId == user.AccountId
            ? new RideRoute(ride.Id.Value, ride.StartedAt, ride.EndedAt, ride.Points, [.. ride.Bumps.Select(bump => bump.Felt)])
            : new Error(RideErrorCodes.Unknown, ErrorKind.NotFound);
    }
}
