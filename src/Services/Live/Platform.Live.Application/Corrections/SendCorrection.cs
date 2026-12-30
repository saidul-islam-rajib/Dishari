using FluentValidation;
using Platform.Application;
using Platform.Dangers;
using Platform.Domain;
using Platform.Live.Application.Roads;
using Platform.Live.Domain.Corrections;
using Platform.Live.Domain.Dangers;
using Platform.Live.Domain.Roads;

namespace Platform.Live.Application.Corrections;

public interface ICorrectionStore
{
    Task LockAsync(Guid id, CancellationToken cancellationToken);

    Task<PlaceCorrection?> FindAsync(PlaceCorrectionId id, CancellationToken cancellationToken);

    Task<IReadOnlyList<PlaceCorrection>> ListWaitingAsync(CancellationToken cancellationToken);

    Task<int> CountAsync(Guid accountId, DateTimeOffset since, CancellationToken cancellationToken);

    Task ForgetAsync(Guid accountId, CancellationToken cancellationToken);

    void Add(PlaceCorrection correction);
}

public sealed record SendCorrection(
    Guid Id,
    CorrectedThing Thing,
    Guid? SubjectId,
    string? Name,
    double? Latitude,
    double? Longitude,
    bool OtherSide,
    string? Note) : ICommand<Unit>
{
    public static AccessRule Access { get; } = AccessRule.SignedIn;
}

public sealed class SendCorrectionValidator : AbstractValidator<SendCorrection>
{
    public const int LongestNote = 500;

    public SendCorrectionValidator()
    {
        RuleFor(request => request.Id).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.Thing).IsInEnum().WithErrorCode(RequestErrorCodes.WrongFormat);
        RuleFor(request => request.SubjectId).NotEmpty().When(request => request.Thing != CorrectedThing.NewLandmark)
            .WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.Name).NotEmpty().When(request => request.Thing == CorrectedThing.NewLandmark)
            .WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.Name).MaximumLength(NameRoadLineValidator.LongestName).WithErrorCode(RequestErrorCodes.TooLong);
        RuleFor(request => request.Latitude).NotNull().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.Longitude).NotNull().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.Note).MaximumLength(LongestNote).WithErrorCode(RequestErrorCodes.TooLong);
    }
}

public sealed record KnownPlace(string Name, Place Place, int? Direction);

public sealed class CorrectedPlaces(Dangers.IDangerStore dangers, ILandmarkStore landmarks)
{
    public async Task<Danger?> FindDangerAsync(Guid? id, CancellationToken cancellationToken) =>
        id is { } known && await dangers.FindAsync(new DangerId(known), cancellationToken) is { State: DangerState.Active } danger
            ? danger
            : null;

    public Task<Landmark?> FindLandmarkAsync(Guid? id, CancellationToken cancellationToken) =>
        id is { } known ? landmarks.FindAsync(new LandmarkId(known), cancellationToken) : Task.FromResult<Landmark?>(null);

    public async Task<KnownPlace?> FindAsync(CorrectedThing thing, Guid? id, CancellationToken cancellationToken) => thing switch
    {
        CorrectedThing.Danger => await FindDangerAsync(id, cancellationToken) is { } danger
            ? new KnownPlace(danger.Type, danger.Facts.Details.Place, danger.Facts.Details.Direction)
            : null,
        CorrectedThing.Landmark => await FindLandmarkAsync(id, cancellationToken) is { } landmark
            ? new KnownPlace(landmark.Name, landmark.Position, null)
            : null,
        _ => null,
    };
}

public sealed class SendCorrectionHandler(
    ICorrectionStore corrections,
    CorrectedPlaces places,
    DangerRules rules,
    ISettings settings,
    ICurrentUser user,
    TimeProvider clock) : IRequestHandler<SendCorrection, Unit>
{
    private static readonly TimeSpan _counted = TimeSpan.FromDays(1);

    public async Task<Result<Unit>> HandleAsync(SendCorrection request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var account = user.AccountId!.Value;
        var id = new PlaceCorrectionId(request.Id);
        await corrections.LockAsync(account, cancellationToken);

        if (await corrections.FindAsync(id, cancellationToken) is not null)
        {
            return Unit.Value;
        }

        var place = Place.Create(request.Latitude!.Value, request.Longitude!.Value);

        if (!place.IsReal || !rules.Area.Holds(place))
        {
            return new Error(RoadErrorCodes.LandmarkOutside, ErrorKind.Invalid, "latitude");
        }

        var known = await settings.ReadAsync(cancellationToken);
        var checkedChange = await CheckAsync(request, place, known.WholeNumber(LiveSettings.CorrectionMetres), cancellationToken);

        if (!checkedChange.Succeeded)
        {
            return checkedChange;
        }

        var now = clock.GetUtcNow();

        if (await corrections.CountAsync(account, now - _counted, cancellationToken) >= known.WholeNumber(LiveSettings.CorrectionsADay))
        {
            return new Error(CorrectionErrorCodes.TooMany, ErrorKind.Limited);
        }

        corrections.Add(new PlaceCorrection(id, account, Describe(request, place), now));
        return Unit.Value;
    }

    private static CorrectedPlace Describe(SendCorrection request, Place place) => new()
    {
        Thing = request.Thing,
        SubjectId = request.Thing == CorrectedThing.NewLandmark ? null : request.SubjectId,
        Name = Clean(request.Name),
        Place = place,
        OtherSide = request is { Thing: CorrectedThing.Danger, OtherSide: true },
        Note = Clean(request.Note),
    };

    private async Task<Result<Unit>> CheckAsync(SendCorrection request, Place place, int most, CancellationToken cancellationToken)
    {
        if (request.Thing == CorrectedThing.NewLandmark)
        {
            return Unit.Value;
        }

        if (await places.FindAsync(request.Thing, request.SubjectId, cancellationToken) is not { } before)
        {
            return new Error(CorrectionErrorCodes.Outdated, ErrorKind.NotFound, "subjectId");
        }

        if (before.Place.MetresTo(place) > most)
        {
            return new Error(
                CorrectionErrorCodes.TooFar,
                ErrorKind.Invalid,
                "latitude",
                new Dictionary<string, object> { ["metres"] = most });
        }

        var turns = request.OtherSide && before.Direction is not null;
        var isRenamed = request.Thing == CorrectedThing.Landmark && Clean(request.Name) is { } name && name != before.Name;
        return before.Place != place || turns || isRenamed
            ? Unit.Value
            : new Error(CorrectionErrorCodes.Unchanged, ErrorKind.Conflict);
    }

    private static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
