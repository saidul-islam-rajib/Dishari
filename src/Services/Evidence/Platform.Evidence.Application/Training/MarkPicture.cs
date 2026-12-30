using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Evidence.Application.Access;
using Platform.Evidence.Domain.Training;

namespace Platform.Evidence.Application.Training;

public sealed record TrainingPictureView(
    Guid Id, PictureOrigin Origin, DateTimeOffset TakenAt, TrainingState State, Marking? Marking)
{
    public static TrainingPictureView Of(TrainingPicture picture)
    {
        ArgumentNullException.ThrowIfNull(picture);
        return new TrainingPictureView(picture.Id.Value, picture.Origin, picture.TakenAt, picture.State, picture.Marking);
    }
}

public sealed record MarkPicture : ICommand<TrainingPictureView>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.MarkPictures);

    public AuditSubject Audit => new("training.mark", Id.ToString(), null) { NeedsReason = false };

    public Guid Id { get; init; }

    public MarkingAnswer Answer { get; init; }

    public IReadOnlyList<MarkedBox>? Boxes { get; init; }

    public string? Light { get; init; }

    public string? Weather { get; init; }

    public IReadOnlyList<string>? Hindrances { get; init; }

    internal Marking ToMarking() => new(
        Answer,
        [.. (Boxes ?? []).OrderBy(box => box.Left).ThenBy(box => box.Top).ThenBy(box => box.Type, StringComparer.Ordinal)],
        Light,
        Weather,
        [.. (Hindrances ?? []).Distinct().Order(StringComparer.Ordinal)]);
}

public sealed class MarkPictureValidator : AbstractValidator<MarkPicture>
{
    public MarkPictureValidator()
    {
        RuleFor(request => request.Id).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.Answer).IsInEnum().WithErrorCode(RequestErrorCodes.WrongFormat);
        RuleForEach(request => request.Boxes).Must(box => box is { Type.Length: > 0 }).WithErrorCode(RequestErrorCodes.Required);
        RuleForEach(request => request.Hindrances).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
    }
}

public sealed class MarkPictureHandler(ITrainingStore training, MarkingDesk desk, MarkRules rules, TimeProvider clock)
    : IRequestHandler<MarkPicture, TrainingPictureView>
{
    public async Task<Result<TrainingPictureView>> HandleAsync(MarkPicture request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var marking = request.ToMarking();

        if (await training.FindAsync(new TrainingPictureId(request.Id), cancellationToken) is { } known
            && known.MarkerId == desk.MarkerId
            && marking.IsSameAs(known.Marking))
        {
            return TrainingPictureView.Of(known);
        }

        var found = await desk.FindHeldAsync(request.Id, cancellationToken);

        if (!found.Succeeded)
        {
            return Result.Failure<TrainingPictureView>(found.Errors);
        }

        var allowed = rules.Check(marking);

        if (!allowed.Succeeded)
        {
            return Result.Failure<TrainingPictureView>(allowed.Errors);
        }

        found.Value.Mark(marking, desk.MarkerId, clock.GetUtcNow());
        return TrainingPictureView.Of(found.Value);
    }
}
