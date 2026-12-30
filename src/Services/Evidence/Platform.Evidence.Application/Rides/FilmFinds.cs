using Platform.Application;
using Platform.Domain;
using Platform.Evidence.Application.Models;
using Platform.Evidence.Application.Reports;
using Platform.Evidence.Application.Uploads;
using Platform.Evidence.Contracts.Events;
using Platform.Evidence.Domain.Finds;
using Platform.Evidence.Domain.Models;
using Platform.Evidence.Domain.Reports;
using Platform.Evidence.Domain.Rides;
using Platform.Evidence.Domain.Uploads;

namespace Platform.Evidence.Application.Rides;

public sealed class FilmFinds(
    IRideStore rides,
    IUploadStore uploads,
    IReportStore reports,
    IModelStore models,
    FindRules rules,
    RideLimits limits,
    IIdentifierSource identifiers,
    IEventPublisher publisher,
    IUnitOfWork work)
{
    private const double Unknown = 0.5;

    public Task<Result<Unit>> KeepAsync(Guid videoId, int model, SeenFilm film, CancellationToken cancellationToken) =>
        work.ExecuteAsync<Unit>(
            async token =>
            {
                await FindAsync(videoId, model, film, token);
                return Unit.Value;
            },
            keepChangesOnFailure: false,
            cancellationToken);

    private async Task FindAsync(Guid videoId, int number, SeenFilm film, CancellationToken cancellationToken)
    {
        if (await models.FindAsync(number, cancellationToken) is not { } model
            || await uploads.FindAsync(new UploadId(videoId), cancellationToken) is not { OwnerId: { } owner })
        {
            return;
        }

        await rides.WaitForTurnAsync(owner, cancellationToken);

        if (await rides.FindOfVideoAsync(owner, videoId, cancellationToken) is not { } ride || ride.LookedVideos.Contains(videoId))
        {
            return;
        }

        var part = ride.Parts.Single(part => part.UploadId == videoId);
        var points = ride.Points
            .Where(point => point.AtMs >= part.StartedMs - limits.LongestGapMs && point.AtMs <= part.EndedMs + limits.LongestGapMs)
            .ToArray();
        var holes = new FilmHoles(rules, limits.LongestGapMs).Find(
            film with { Looks = [.. film.Looks.Select(look => look with { AtMs = look.AtMs + part.StartedMs })] }, points);
        var scale = await ReadScaleAsync(model, cancellationToken);
        ride.Look(videoId, [.. holes.Select(hole => Describe(hole, videoId, number, scale))]);
        var pictures = ride.FindsIn(videoId).SelectMany(find => find.Pictures).ToArray();

        if (pictures.Length > 0)
        {
            await publisher.PublishAsync(
                new PicturesWanted(videoId, [.. pictures.Select(picture => new PictureMoment(picture.Id, picture.AtMs - part.StartedMs))]),
                videoId.ToString());
        }
    }

    private async Task<ChanceScale> ReadScaleAsync(PotholeModel model, CancellationToken cancellationToken)
    {
        var scores = model.Facts.Scores;
        return ChanceScale.Fit(
            await reports.ListJudgedAsync(model.Number, cancellationToken),
            scores.Level,
            scores.All.Right?.Value ?? Unknown,
            rules.Chance);
    }

    private RideFind Describe(FilmHole hole, Guid videoId, int model, ChanceScale scale) => new(
        identifiers.Next(),
        videoId,
        hole.Type,
        new ModelFind(model, hole.Certainty, scale.ChanceOf(hole.Certainty), hole.WidthMetres, Alone: true),
        hole.Point with { AtMs = hole.Best(rules)[0].AtMs },
        [.. hole.Best(rules).Select(sighting => new RidePicture(identifiers.Next(), sighting.AtMs))]);
}
