using FluentValidation;
using Platform.Application;
using Platform.Dangers;
using Platform.Domain;
using Platform.Live.Application.Access;
using Platform.Live.Domain.Dangers;
using Platform.Live.Domain.Roads;

namespace Platform.Live.Application.Roads;

public interface ILandmarkStore
{
    Task<IReadOnlyList<Landmark>> ListAsync(CancellationToken cancellationToken);

    Task<Landmark?> FindAsync(LandmarkId id, CancellationToken cancellationToken);

    void Add(Landmark landmark);

    void Remove(Landmark landmark);
}

public sealed record LandmarkView(Guid Id, string Name, double Latitude, double Longitude, int Version)
{
    public static LandmarkView From(Landmark landmark)
    {
        ArgumentNullException.ThrowIfNull(landmark);
        return new LandmarkView(landmark.Id.Value, landmark.Name, landmark.Latitude, landmark.Longitude, landmark.Version);
    }
}

public sealed record ListLandmarks : IQuery<IReadOnlyList<LandmarkView>>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ViewDangers);
}

public sealed class ListLandmarksHandler(ILandmarkStore landmarks) : IRequestHandler<ListLandmarks, IReadOnlyList<LandmarkView>>
{
    public async Task<Result<IReadOnlyList<LandmarkView>>> HandleAsync(ListLandmarks request, CancellationToken cancellationToken) =>
        Result.Success<IReadOnlyList<LandmarkView>>(
            [.. (await landmarks.ListAsync(cancellationToken)).Select(LandmarkView.From)]);
}

public sealed record SaveLandmark(Guid Id, string? Name, double? Latitude, double? Longitude, int Version, string? Reason)
    : ICommand<LandmarkView>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ChangeRoads);

    public AuditSubject Audit => new("landmarks.save", Id.ToString(), Reason);
}

public sealed class SaveLandmarkValidator : AbstractValidator<SaveLandmark>
{
    public SaveLandmarkValidator()
    {
        RuleFor(request => request.Id).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.Name).Cascade(CascadeMode.Stop)
            .NotEmpty().WithErrorCode(RequestErrorCodes.Required)
            .MaximumLength(NameRoadLineValidator.LongestName).WithErrorCode(RequestErrorCodes.TooLong);
        RuleFor(request => request.Latitude).NotNull().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.Longitude).NotNull().WithErrorCode(RequestErrorCodes.Required);
    }
}

public sealed class SaveLandmarkHandler(ILandmarkStore landmarks, DangerRules rules) : IRequestHandler<SaveLandmark, LandmarkView>
{
    public async Task<Result<LandmarkView>> HandleAsync(SaveLandmark request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var place = new Place(request.Latitude!.Value, request.Longitude!.Value);

        if (!place.IsReal || !rules.Area.Holds(place))
        {
            return new Error(RoadErrorCodes.LandmarkOutside, ErrorKind.Invalid, "latitude");
        }

        var id = new LandmarkId(request.Id);
        var known = await landmarks.FindAsync(id, cancellationToken);

        if ((known?.Version ?? 0) != request.Version)
        {
            return new Error(RequestErrorCodes.ChangedMeanwhile, ErrorKind.Conflict);
        }

        var name = request.Name!.Trim();

        if (known is null)
        {
            known = new Landmark(id, name, place);
            landmarks.Add(known);
        }
        else
        {
            known.Change(name, place);
        }

        return LandmarkView.From(known);
    }
}

public sealed record RemoveLandmark(Guid Id, int Version, string? Reason) : ICommand<Unit>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ChangeRoads);

    public AuditSubject Audit => new("landmarks.remove", Id.ToString(), Reason);
}

public sealed class RemoveLandmarkHandler(ILandmarkStore landmarks) : IRequestHandler<RemoveLandmark, Unit>
{
    public async Task<Result<Unit>> HandleAsync(RemoveLandmark request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var known = request.Id == Guid.Empty ? null : await landmarks.FindAsync(new LandmarkId(request.Id), cancellationToken);

        if (known is null)
        {
            return new Error(RoadErrorCodes.UnknownLandmark, ErrorKind.NotFound, "id");
        }

        if (known.Version != request.Version)
        {
            return new Error(RequestErrorCodes.ChangedMeanwhile, ErrorKind.Conflict);
        }

        landmarks.Remove(known);
        return Unit.Value;
    }
}
