using FluentValidation;
using Platform.Application;
using Platform.Dangers;
using Platform.Domain;
using Platform.Evidence.Application.Access;
using Platform.Evidence.Application.Uploads;
using Platform.Evidence.Domain.Training;
using Platform.Evidence.Domain.Uploads;

namespace Platform.Evidence.Application.Training;

public sealed record AddTrainingPicture(Guid FileId) : ICommand<TrainingPictureView>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.MarkPictures);

    public AuditSubject Audit => new("training.add", FileId.ToString(), null) { NeedsReason = false };
}

public sealed class AddTrainingPictureValidator : AbstractValidator<AddTrainingPicture>
{
    public AddTrainingPictureValidator() =>
        RuleFor(request => request.FileId).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
}

public sealed class AddTrainingPictureHandler(ITrainingStore training, TrainingLine line)
    : IRequestHandler<AddTrainingPicture, TrainingPictureView>
{
    public async Task<Result<TrainingPictureView>> HandleAsync(AddTrainingPicture request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (await training.FindReportOfAsync(request.FileId, cancellationToken) is not { } report)
        {
            return new Error(TrainingErrorCodes.NoPicture, ErrorKind.NotFound, "fileId");
        }

        var place = new Place(report.Sighting.Latitude, report.Sighting.Longitude);
        var added = await line.AddAsync(request.FileId, place, report.Sighting.SeenAt, cancellationToken);
        return added.Succeeded ? TrainingPictureView.Of(added.Value) : Result.Failure<TrainingPictureView>(added.Errors);
    }
}

public sealed class TrainingLine(
    ITrainingStore training, IUploadStore uploads, RoadGrid grid, ISettings settings, TimeProvider clock)
{
    public async Task<Result<TrainingPicture>> AddAsync(
        Guid fileId, Place place, DateTimeOffset takenAt, CancellationToken cancellationToken) =>
        await AddAsync(await uploads.FindAsync(new UploadId(fileId), cancellationToken), place, takenAt, cancellationToken);

    public async Task<Result<TrainingPicture>> AddAsync(
        Upload? upload, Place place, DateTimeOffset takenAt, CancellationToken cancellationToken)
    {
        if (upload is not { Plan.Kind: FileKind.Picture, OwnerId: { } sender, HiddenAt: null, State: UploadState.Checked })
        {
            return new Error(TrainingErrorCodes.NoPicture, ErrorKind.NotFound, "fileId");
        }

        var id = new TrainingPictureId(upload.Id.Value);

        if (await training.FindAsync(id, cancellationToken) is { } known)
        {
            return known;
        }

        var origin = upload.VideoId is null ? PictureOrigin.Rider : PictureOrigin.Team;

        var values = await settings.ReadAsync(cancellationToken);

        if (origin == PictureOrigin.Rider && !values.Switch(EvidenceSettings.RiderPictures))
        {
            return new Error(TrainingErrorCodes.RiderPicturesOff, ErrorKind.Conflict, "fileId");
        }

        var shares = new SideShares(
            values.WholeNumber(EvidenceSettings.HiddenPercent), values.WholeNumber(EvidenceSettings.TuningPercent));
        var squares = await training.OpenSquaresAsync(
            [.. grid.SquaresNear(place).Select(key => RoadSquare.Choose(key, shares))], cancellationToken);
        var source = new PictureSource(origin, sender, place, RoadSquare.SideOf(squares), takenAt);
        var picture = new TrainingPicture(id, source, clock.GetUtcNow());
        upload.KeepForTraining();
        training.Add(picture);
        return picture;
    }
}
