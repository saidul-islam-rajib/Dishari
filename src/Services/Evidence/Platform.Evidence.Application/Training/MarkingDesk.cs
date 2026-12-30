using Platform.Application;
using Platform.Domain;
using Platform.Evidence.Application.Access;
using Platform.Evidence.Application.Files;
using Platform.Evidence.Application.Uploads;
using Platform.Evidence.Domain.Training;
using Platform.Evidence.Domain.Uploads;

namespace Platform.Evidence.Application.Training;

public sealed record MarkingTurn(TrainingPictureView? Picture, DateTimeOffset? HeldUntil, int Waiting);

public sealed class MarkingDesk(ITrainingStore training, ISettings settings, ICurrentUser user, TimeProvider clock)
{
    public Guid MarkerId => user.AccountId!.Value;

    public async Task<MarkingTurn> TakeAsync(CancellationToken cancellationToken)
    {
        await training.WaitForTurnAsync(MarkerId, cancellationToken);
        var now = clock.GetUtcNow();
        var picture = await training.FindHeldAsync(MarkerId, now, cancellationToken)
            ?? await training.FindNextAsync(MarkerId, now, cancellationToken);
        var waiting = await training.CountAsync(MarkerId, now, cancellationToken);

        if (picture is null)
        {
            return new MarkingTurn(null, null, waiting);
        }

        return await HoldAsync(picture, waiting, cancellationToken);
    }

    public async Task<Result<MarkingTurn>> KeepAsync(Guid id, CancellationToken cancellationToken)
    {
        var found = await FindHeldAsync(id, cancellationToken);
        return found.Succeeded
            ? await HoldAsync(found.Value, await training.CountAsync(MarkerId, clock.GetUtcNow(), cancellationToken), cancellationToken)
            : Result.Failure<MarkingTurn>(found.Errors);
    }

    public async Task<Result<TrainingPicture>> FindHeldAsync(Guid id, CancellationToken cancellationToken)
    {
        if (await training.FindAsync(new TrainingPictureId(id), cancellationToken) is not { } picture)
        {
            return new Error(TrainingErrorCodes.Unknown, ErrorKind.NotFound, "id");
        }

        var held = picture.CheckHold(MarkerId, clock.GetUtcNow());
        return held.Succeeded ? picture : Result.Failure<TrainingPicture>(held.Errors);
    }

    private async Task<MarkingTurn> HoldAsync(TrainingPicture picture, int waiting, CancellationToken cancellationToken)
    {
        var minutes = (await settings.ReadAsync(cancellationToken)).WholeNumber(EvidenceSettings.MarkingMinutes);
        var until = clock.GetUtcNow().AddMinutes(minutes);
        picture.Hold(MarkerId, until);
        return new MarkingTurn(TrainingPictureView.Of(picture) with { Marking = null }, until, waiting);
    }
}

public sealed record TakePicture : ICommand<MarkingTurn>, IReservesWork
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.MarkPictures);
}

public sealed class TakePictureHandler(MarkingDesk desk) : IRequestHandler<TakePicture, MarkingTurn>
{
    public async Task<Result<MarkingTurn>> HandleAsync(TakePicture request, CancellationToken cancellationToken) =>
        await desk.TakeAsync(cancellationToken);
}

public sealed record KeepPicture(Guid Id) : ICommand<MarkingTurn>, IReservesWork
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.MarkPictures);
}

public sealed class KeepPictureHandler(MarkingDesk desk) : IRequestHandler<KeepPicture, MarkingTurn>
{
    public Task<Result<MarkingTurn>> HandleAsync(KeepPicture request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return desk.KeepAsync(request.Id, cancellationToken);
    }
}

public sealed record GivePictureBack(Guid Id) : ICommand<Unit>, IReservesWork
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.MarkPictures);
}

public sealed class GivePictureBackHandler(MarkingDesk desk) : IRequestHandler<GivePictureBack, Unit>
{
    public async Task<Result<Unit>> HandleAsync(GivePictureBack request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var found = await desk.FindHeldAsync(request.Id, cancellationToken);

        if (!found.Succeeded)
        {
            return Result.Failure<Unit>(found.Errors);
        }

        found.Value.LetGo();
        return Unit.Value;
    }
}

public sealed record ViewTrainingPicture(Guid Id, WantedRange? Range) : IQuery<FileView>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.MarkPictures);
}

public sealed class ViewTrainingPictureHandler(MarkingDesk desk, IUploadStore uploads, FileViewer viewer, ViewWatch watch)
    : IRequestHandler<ViewTrainingPicture, FileView>
{
    public async Task<Result<FileView>> HandleAsync(ViewTrainingPicture request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var held = await desk.FindHeldAsync(request.Id, cancellationToken);

        if (!held.Succeeded)
        {
            return Result.Failure<FileView>(held.Errors);
        }

        if (await uploads.FindAsync(new UploadId(request.Id), cancellationToken) is not { } upload)
        {
            return new Error(UploadErrorCodes.Unknown, ErrorKind.NotFound);
        }

        var allowed = await watch.CheckAsync(desk.MarkerId, upload.Id, cancellationToken);
        return allowed.Succeeded
            ? await viewer.OpenAsync(upload, request.Range, cancellationToken)
            : Result.Failure<FileView>(allowed.Errors);
    }
}
