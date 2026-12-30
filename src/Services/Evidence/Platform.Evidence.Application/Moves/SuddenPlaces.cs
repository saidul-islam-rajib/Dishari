using FluentValidation;
using Platform.Application;
using Platform.Dangers;
using Platform.Domain;
using Platform.Evidence.Application.Access;
using Platform.Evidence.Domain.Moves;

namespace Platform.Evidence.Application.Moves;

public sealed record SuddenPlaceView(
    Guid Id, Place Place, int? Direction, int Riders, int Brakes, int Swerves, DateTimeOffset LastHour);

public sealed record ListSuddenPlaces(Guid? After, int? Size) : IQuery<Page<SuddenPlaceView>>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ReviewReports);
}

public sealed class ListSuddenPlacesValidator : AbstractValidator<ListSuddenPlaces>
{
    public ListSuddenPlacesValidator() => RuleFor(request => request.Size).IsPageSize();
}

public sealed class ListSuddenPlacesHandler(IMoveStore moves) : IRequestHandler<ListSuddenPlaces, Page<SuddenPlaceView>>
{
    public async Task<Result<Page<SuddenPlaceView>>> HandleAsync(ListSuddenPlaces request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var size = request.Size ?? PageSize.Default;
        var places = await moves.ListWaitingAsync(request.After, size + 1, cancellationToken);
        return places
            .Select(place => new SuddenPlaceView(
                place.Id.Value, place.Spot, place.Direction, place.Riders, place.Brakes, place.Swerves, place.LastHour))
            .ToPage(size);
    }
}

public sealed record CloseSuddenPlace(Guid Id, string? Reason) : ICommand<Unit>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ReviewReports);

    public AuditSubject Audit => new("moves.close_place", Id.ToString(), Reason);
}

public sealed class CloseSuddenPlaceValidator : AbstractValidator<CloseSuddenPlace>
{
    public CloseSuddenPlaceValidator() =>
        RuleFor(request => request.Reason).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
}

public sealed class CloseSuddenPlaceHandler(IMoveStore moves, TimeProvider clock) : IRequestHandler<CloseSuddenPlace, Unit>
{
    public async Task<Result<Unit>> HandleAsync(CloseSuddenPlace request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return await moves.FindPlaceAsync(new SuddenPlaceId(request.Id), cancellationToken) is { } place
            ? place.Close(clock.GetUtcNow())
            : new Error(MoveErrorCodes.UnknownPlace, ErrorKind.NotFound, "id");
    }
}
