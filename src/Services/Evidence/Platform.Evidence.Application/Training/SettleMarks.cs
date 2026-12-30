using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Evidence.Application.Access;
using Platform.Evidence.Application.Files;
using Platform.Evidence.Application.Uploads;
using Platform.Evidence.Domain.Training;
using Platform.Evidence.Domain.Uploads;

namespace Platform.Evidence.Application.Training;

public sealed record Disagreement(TrainingPictureView Picture, Marking First, Marking Second);

public sealed record ListDisagreements(Guid? After, int? Size) : IQuery<Page<Disagreement>>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.SettleMarks);
}

public sealed class ListDisagreementsValidator : AbstractValidator<ListDisagreements>
{
    public ListDisagreementsValidator() => RuleFor(request => request.Size).IsPageSize();
}

public sealed class ListDisagreementsHandler(ITrainingStore training) : IRequestHandler<ListDisagreements, Page<Disagreement>>
{
    public async Task<Result<Page<Disagreement>>> HandleAsync(ListDisagreements request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var size = request.Size ?? PageSize.Default;
        var found = await training.ListDisputedAsync(request.After, size + 1, cancellationToken);
        return found
            .Select(picture => new Disagreement(TrainingPictureView.Of(picture), picture.Marking!, picture.SecondMarking!))
            .ToPage(size);
    }
}

public sealed record SettleMarks : MarksInput, ICommand<TrainingPictureView>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.SettleMarks);

    public AuditSubject Audit => new("training.settle", Id.ToString(), Reason);

    public string? Reason { get; init; }
}

public sealed class SettleMarksValidator : AbstractValidator<SettleMarks>
{
    public SettleMarksValidator() => Include(new MarksInputValidator());
}

public sealed class SettleMarksHandler(ITrainingStore training, MarkRules rules, ICurrentUser user, TimeProvider clock)
    : IRequestHandler<SettleMarks, TrainingPictureView>
{
    public async Task<Result<TrainingPictureView>> HandleAsync(SettleMarks request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (await training.FindAsync(new TrainingPictureId(request.Id), cancellationToken) is not { } picture)
        {
            return new Error(TrainingErrorCodes.Unknown, ErrorKind.NotFound, "id");
        }

        var marking = request.ToMarking();
        var allowed = rules.Check(marking);

        if (allowed.Succeeded)
        {
            allowed = picture.Settle(marking, user.AccountId!.Value, clock.GetUtcNow());
        }

        return allowed.Succeeded ? TrainingPictureView.Of(picture) : Result.Failure<TrainingPictureView>(allowed.Errors);
    }
}

public sealed record ViewDisputedPicture(Guid Id, WantedRange? Range) : IQuery<FileView>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.SettleMarks);
}

public sealed class ViewDisputedPictureHandler(ITrainingStore training, WatchedViewer viewer)
    : IRequestHandler<ViewDisputedPicture, FileView>
{
    public async Task<Result<FileView>> HandleAsync(ViewDisputedPicture request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return await training.FindAsync(new TrainingPictureId(request.Id), cancellationToken) is { State: TrainingState.Disputed }
            ? await viewer.OpenAsync(request.Id, request.Range, cancellationToken)
            : new Error(TrainingErrorCodes.Unknown, ErrorKind.NotFound, "id");
    }
}
