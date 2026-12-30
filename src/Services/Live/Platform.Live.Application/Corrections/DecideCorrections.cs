using Platform.Application;
using Platform.Dangers;
using Platform.Domain;
using Platform.Live.Application.Access;
using Platform.Live.Application.Dangers;
using Platform.Live.Application.Roads;
using Platform.Live.Domain.Corrections;
using Platform.Live.Domain.Roads;

namespace Platform.Live.Application.Corrections;

public sealed record CorrectionView(
    Guid Id,
    CorrectedThing Thing,
    string? Name,
    KnownPlace? Before,
    double Latitude,
    double Longitude,
    double? Metres,
    bool OtherSide,
    string? Note,
    DateTimeOffset SentAt);

public sealed record ListCorrections : IQuery<IReadOnlyList<CorrectionView>>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.DecideCorrections);
}

public sealed class ListCorrectionsHandler(ICorrectionStore corrections, CorrectedPlaces places)
    : IRequestHandler<ListCorrections, IReadOnlyList<CorrectionView>>
{
    public async Task<Result<IReadOnlyList<CorrectionView>>> HandleAsync(ListCorrections request, CancellationToken cancellationToken)
    {
        var views = new List<CorrectionView>();

        foreach (var correction in await corrections.ListWaitingAsync(cancellationToken))
        {
            var before = await places.FindAsync(correction.Thing, correction.SubjectId, cancellationToken);
            views.Add(new CorrectionView(
                correction.Id.Value,
                correction.Thing,
                correction.Name,
                before,
                correction.Latitude,
                correction.Longitude,
                before?.Place.MetresTo(correction.Position),
                correction.OtherSide,
                correction.Note,
                correction.SentAt));
        }

        return Result.Success<IReadOnlyList<CorrectionView>>(views);
    }
}

public sealed record DecideCorrection(Guid Id, bool IsRight, string? Reason) : ICommand<Unit>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.DecideCorrections);

    public AuditSubject Audit => new(IsRight ? "corrections.approve" : "corrections.refuse", Id.ToString(), Reason);
}

public sealed class DecideCorrectionHandler(
    ICorrectionStore corrections,
    CorrectedPlaces places,
    ILandmarkStore landmarks,
    DangerWork work,
    ICurrentUser user,
    TimeProvider clock) : IRequestHandler<DecideCorrection, Unit>
{
    private const int HalfCircle = 180;
    private const int FullCircle = 360;

    public async Task<Result<Unit>> HandleAsync(DecideCorrection request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        await corrections.LockAsync(request.Id, cancellationToken);

        if (await corrections.FindAsync(new PlaceCorrectionId(request.Id), cancellationToken) is not { } correction)
        {
            return new Error(CorrectionErrorCodes.Unknown, ErrorKind.NotFound, "id");
        }

        var decided = correction.Decide(request.IsRight, user.AccountId!.Value, clock.GetUtcNow());
        return decided.Succeeded && request.IsRight
            ? await ApplyAsync(correction, request.Reason, cancellationToken)
            : decided;
    }

    private async Task<Result<Unit>> ApplyAsync(PlaceCorrection correction, string? reason, CancellationToken cancellationToken)
    {
        if (correction.Thing == CorrectedThing.NewLandmark)
        {
            landmarks.Add(new Landmark(new LandmarkId(correction.Id.Value), correction.Name!, correction.Position));
            return Unit.Value;
        }

        if (correction.Thing == CorrectedThing.Danger)
        {
            return await MoveDangerAsync(correction, reason, cancellationToken);
        }

        if (await places.FindLandmarkAsync(correction.SubjectId, cancellationToken) is not { } landmark)
        {
            return Outdated();
        }

        landmark.Change(correction.Name ?? landmark.Name, correction.Position);
        return Unit.Value;
    }

    private async Task<Result<Unit>> MoveDangerAsync(PlaceCorrection correction, string? reason, CancellationToken cancellationToken)
    {
        if (await places.FindDangerAsync(correction.SubjectId, cancellationToken) is not { } danger)
        {
            return Outdated();
        }

        var before = danger.Facts.Details;
        var details = before with
        {
            Place = correction.Position,
            Direction = correction.OtherSide ? (before.Direction + HalfCircle) % FullCircle : before.Direction,
        };
        var type = await work.CheckAsync(details, cancellationToken);
        return type.Succeeded
            ? danger.Change(details, type.Value.State, work.Stamp(reason))
            : Result.Failure<Unit>(type.Errors);
    }

    private static Error Outdated() => new(CorrectionErrorCodes.Outdated, ErrorKind.Conflict, "id");
}
