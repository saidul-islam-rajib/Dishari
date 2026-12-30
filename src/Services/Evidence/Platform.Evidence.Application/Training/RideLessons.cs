using Platform.Application;
using Platform.Domain;
using Platform.Evidence.Application.Rides;
using Platform.Evidence.Application.Uploads;
using Platform.Evidence.Domain.Rides;
using Platform.Evidence.Domain.Uploads;

namespace Platform.Evidence.Application.Training;

public sealed class RideLessons(
    IRideStore rides, IUploadStore uploads, TrainingLine line, IUnitOfWork work, TimeProvider clock)
{
    public async Task<IReadOnlyList<Guid>> ListAsync(Guid videoId, CancellationToken cancellationToken) =>
        await FindRideAsync(videoId, cancellationToken) is { } ride
            ? [.. ride.LessonsIn(videoId).Select(lesson => lesson.PictureId)]
            : [];

    public Task<Result<Unit>> AddAsync(
        Guid videoId, KeptPicture picture, string checkedBy, CancellationToken cancellationToken) =>
        work.ExecuteAsync<Unit>(
            async token =>
            {
                if (await FindRideAsync(videoId, token) is { } ride
                    && ride.LessonsIn(videoId).FirstOrDefault(lesson => lesson.PictureId == picture.Id) is { } lesson)
                {
                    await AddAsync(ride, lesson, picture, checkedBy, token);
                }

                return Unit.Value;
            },
            keepChangesOnFailure: false,
            cancellationToken);

    private async Task AddAsync(
        Ride ride, RideLesson lesson, KeptPicture picture, string checkedBy, CancellationToken cancellationToken)
    {
        await rides.WaitForTurnAsync(ride.CollectorId, cancellationToken);
        var id = new UploadId(picture.Id);

        if (await uploads.FindAsync(id, cancellationToken) is not { } upload)
        {
            upload = Upload.CutFrom(
                lesson.VideoId,
                id,
                ride.CollectorId,
                new CheckedCopy(picture.ContentType, picture.Bytes, checkedBy),
                clock.GetUtcNow());
            uploads.Add(upload);
        }

        await line.AddAsync(upload, lesson.Place, ride.TimeOf(lesson.AtMs), cancellationToken);
    }

    private async Task<Ride?> FindRideAsync(Guid videoId, CancellationToken cancellationToken) =>
        await uploads.FindAsync(new UploadId(videoId), cancellationToken) is { OwnerId: { } owner }
            ? await rides.FindOfVideoAsync(owner, videoId, cancellationToken)
            : null;
}
