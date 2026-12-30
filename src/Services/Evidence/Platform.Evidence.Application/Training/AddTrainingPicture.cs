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

public sealed class TrainingLine(ITrainingStore training, IUploadStore uploads, ISettings settings, TimeProvider clock)
{
    public async Task<Result<TrainingPicture>> AddAsync(
        Guid fileId, Place place, DateTimeOffset takenAt, CancellationToken cancellationToken)
    {
        var id = new TrainingPictureId(fileId);

        if (await training.FindAsync(id, cancellationToken) is { } known)
        {
            return known;
        }

        if (await uploads.FindAsync(new UploadId(fileId), cancellationToken)
            is not { Plan.Kind: FileKind.Picture, OwnerId: { } sender, HiddenAt: null, State: UploadState.Checked } upload)
        {
            return new Error(TrainingErrorCodes.NoPicture, ErrorKind.NotFound, "fileId");
        }

        var origin = upload.VideoId is null ? PictureOrigin.Rider : PictureOrigin.Team;

        if (origin == PictureOrigin.Rider
            && !(await settings.ReadAsync(cancellationToken)).Switch(EvidenceSettings.RiderPictures))
        {
            return new Error(TrainingErrorCodes.RiderPicturesOff, ErrorKind.Conflict, "fileId");
        }

        var picture = new TrainingPicture(id, new PictureSource(origin, sender, place, takenAt), clock.GetUtcNow());
        upload.KeepForTraining();
        training.Add(picture);
        return picture;
    }
}
