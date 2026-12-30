using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Evidence.Application.Access;
using Platform.Evidence.Application.Files;
using Platform.Evidence.Application.Uploads;
using Platform.Evidence.Domain.Training;
using Platform.Evidence.Domain.Uploads;

namespace Platform.Evidence.Application.Training;

public enum GuideGroup
{
    Danger,
    Lookalike,
    Ignored,
}

public sealed record GuideText(string About);

public sealed record GuideSource(string Key, string Link, IReadOnlyDictionary<string, ChoiceText> Texts);

public sealed record OfficialWord(string Source, string Text);

public sealed record SizeLevel(string Key, int FromDepthMm, int FromWidthMm, IReadOnlyDictionary<string, ChoiceText> Texts);

public sealed record SizeGuide(string Source, IReadOnlyList<SizeLevel> Levels);

public sealed record GuideKind(
    string Key,
    GuideGroup Group,
    IReadOnlyDictionary<string, ChoiceText> Names,
    IReadOnlyDictionary<string, GuideText> Texts,
    OfficialWord? Word);

public sealed record MarkingGuide(IReadOnlyList<GuideSource> Sources, SizeGuide Sizes, IReadOnlyList<GuideKind> Kinds);

public sealed record GuideExample(string Kind, Guid PictureId);

public sealed record PictureGuide(MarkingGuide Guide, IReadOnlyList<GuideExample> Examples);

public interface IGuideStore
{
    Task<IReadOnlyList<GuideExample>> ListAsync(CancellationToken cancellationToken);

    Task<GuidePicture?> FindAsync(string kind, TrainingPictureId id, CancellationToken cancellationToken);

    Task<bool> HoldsAsync(TrainingPictureId id, CancellationToken cancellationToken);

    Task<int> CountAsync(string kind, CancellationToken cancellationToken);

    void Add(GuidePicture picture);

    void Remove(GuidePicture picture);
}

public sealed record ReadPictureGuide : IQuery<PictureGuide>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.MarkPictures);
}

public sealed class ReadPictureGuideHandler(MarkingGuide guide, IGuideStore examples) : IRequestHandler<ReadPictureGuide, PictureGuide>
{
    public async Task<Result<PictureGuide>> HandleAsync(ReadPictureGuide request, CancellationToken cancellationToken) =>
        new PictureGuide(guide, await examples.ListAsync(cancellationToken));
}

public sealed record ChangeGuideExample(string? Kind, Guid PictureId, bool IsShown) : ICommand<Unit>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.SettleMarks);

    public AuditSubject Audit => new(IsShown ? "training.guide_add" : "training.guide_remove", $"{Kind} {PictureId}", null) { NeedsReason = false };
}

public sealed class ChangeGuideExampleValidator : AbstractValidator<ChangeGuideExample>
{
    public ChangeGuideExampleValidator(MarkingGuide guide)
    {
        RuleFor(request => request.PictureId).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.Kind).Cascade(CascadeMode.Stop)
            .NotEmpty().WithErrorCode(RequestErrorCodes.Required)
            .Must(kind => guide.Kinds.Any(known => known.Key == kind)).WithErrorCode(TrainingErrorCodes.UnknownName);
    }
}

public sealed class ChangeGuideExampleHandler(
    IGuideStore examples, ITrainingStore training, IUploadStore uploads, ISettings settings, TimeProvider clock)
    : IRequestHandler<ChangeGuideExample, Unit>
{
    public async Task<Result<Unit>> HandleAsync(ChangeGuideExample request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var id = new TrainingPictureId(request.PictureId);
        var known = await examples.FindAsync(request.Kind!, id, cancellationToken);

        if (!request.IsShown)
        {
            if (known is not null)
            {
                examples.Remove(known);
            }

            return Unit.Value;
        }

        if (known is not null)
        {
            return Unit.Value;
        }

        if (await training.FindAsync(id, cancellationToken) is null
            || await uploads.FindAsync(new UploadId(request.PictureId), cancellationToken) is not { State: UploadState.Checked, HiddenAt: null })
        {
            return new Error(TrainingErrorCodes.Unknown, ErrorKind.NotFound, "pictureId");
        }

        var most = (await settings.ReadAsync(cancellationToken)).WholeNumber(EvidenceSettings.GuidePictures);

        if (await examples.CountAsync(request.Kind!, cancellationToken) >= most)
        {
            return new Error(TrainingErrorCodes.GuideFull, ErrorKind.Conflict, "kind", new Dictionary<string, object> { ["limit"] = most });
        }

        examples.Add(new GuidePicture(request.Kind!, id, clock.GetUtcNow()));
        return Unit.Value;
    }
}

public sealed record ViewGuidePicture(Guid Id, WantedRange? Range) : IQuery<FileView>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.MarkPictures);
}

public sealed class ViewGuidePictureHandler(IGuideStore examples, WatchedViewer viewer) : IRequestHandler<ViewGuidePicture, FileView>
{
    public async Task<Result<FileView>> HandleAsync(ViewGuidePicture request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return await examples.HoldsAsync(new TrainingPictureId(request.Id), cancellationToken)
            ? await viewer.OpenAsync(request.Id, request.Range, cancellationToken)
            : new Error(TrainingErrorCodes.Unknown, ErrorKind.NotFound, "id");
    }
}
