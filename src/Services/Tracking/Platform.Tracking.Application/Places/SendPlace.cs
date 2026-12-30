using FluentValidation;
using Platform.Application;
using Platform.Dangers;
using Platform.Domain;

namespace Platform.Tracking.Application.Places;

public sealed record SendPlace(Place Place, bool IsStanding) : IQuery<Unit>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class SendPlaceValidator : AbstractValidator<SendPlace>
{
    public SendPlaceValidator() =>
        RuleFor(request => request.Place).Must(place => place?.IsReal == true).WithErrorCode(RequestErrorCodes.OutOfRange);
}

public sealed class SendPlaceHandler(IPlaceBook places, ISettings settings, ICurrentUser user) : IRequestHandler<SendPlace, Unit>
{
    public async Task<Result<Unit>> HandleAsync(SendPlace request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var fresh = (await settings.ReadAsync(cancellationToken)).Seconds(TrackingSettings.FreshSeconds);
        return await places.KeepAsync(new PhonePlace(user.AccountId!.Value, request.Place, request.IsStanding), fresh, cancellationToken)
            ? Unit.Value
            : new Error(PlaceErrorCodes.NotKept, ErrorKind.Unavailable);
    }
}

public sealed record StopPlace : IQuery<Unit>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class StopPlaceHandler(IPlaceBook places, ICurrentUser user) : IRequestHandler<StopPlace, Unit>
{
    public async Task<Result<Unit>> HandleAsync(StopPlace request, CancellationToken cancellationToken) =>
        await places.ForgetAsync(user.AccountId!.Value, cancellationToken)
            ? Unit.Value
            : new Error(PlaceErrorCodes.NotKept, ErrorKind.Unavailable);
}

public sealed record FindRidersNearby(Place Place, int ReachMetres) : IQuery<IReadOnlyList<PhonePlace>>
{
    public static AccessRule Access => AccessRule.Anyone;
}

public sealed class FindRidersNearbyHandler(IPlaceBook places, ISettings settings)
    : IRequestHandler<FindRidersNearby, IReadOnlyList<PhonePlace>>
{
    public async Task<Result<IReadOnlyList<PhonePlace>>> HandleAsync(FindRidersNearby request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var most = (await settings.ReadAsync(cancellationToken)).WholeNumber(TrackingSettings.MostNearby);
        return await places.FindAsync(request.Place, request.ReachMetres, most, cancellationToken) is { } found
            ? Result.Success(found)
            : Result.Failure<IReadOnlyList<PhonePlace>>([new Error(PlaceErrorCodes.NotKept, ErrorKind.Unavailable)]);
    }
}
