using System.Security.Cryptography;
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

public abstract record MarksInput
{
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

public sealed record MarkPicture : MarksInput, ICommand<TrainingPictureView>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.MarkPictures);

    public AuditSubject Audit => new("training.mark", Id.ToString(), null) { NeedsReason = false };
}

public sealed class MarkPictureValidator : AbstractValidator<MarkPicture>
{
    public MarkPictureValidator() => Include(new MarksInputValidator());
}

public sealed class MarksInputValidator : AbstractValidator<MarksInput>
{
    public MarksInputValidator()
    {
        RuleFor(request => request.Id).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.Answer).IsInEnum().WithErrorCode(RequestErrorCodes.WrongFormat);
        RuleForEach(request => request.Boxes).Must(box => box is { Type.Length: > 0 }).WithErrorCode(RequestErrorCodes.Required);
        RuleForEach(request => request.Hindrances).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
    }
}

public sealed class MarkPictureHandler(ITrainingStore training, MarkingDesk desk, MarkRules rules, ISettings settings, TimeProvider clock)
    : IRequestHandler<MarkPicture, TrainingPictureView>
{
    private const int Whole = 100;

    public async Task<Result<TrainingPictureView>> HandleAsync(MarkPicture request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var marking = request.ToMarking();

        if (await training.FindAsync(new TrainingPictureId(request.Id), cancellationToken) is { } known
            && known.HasMarks(marking, desk.MarkerId))
        {
            return Show(marking, known);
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

        var values = await settings.ReadAsync(cancellationToken);
        var policy = new MarkingPolicy(
            RandomNumberGenerator.GetInt32(Whole) < values.WholeNumber(EvidenceSettings.SecondMarksPercent),
            new Agreement((double)values.WholeNumber(EvidenceSettings.AgreedPercent) / Whole));
        found.Value.Mark(marking, desk.MarkerId, policy, clock.GetUtcNow());
        return Show(marking, found.Value);
    }

    private static TrainingPictureView Show(Marking marking, TrainingPicture picture) => TrainingPictureView.Of(picture) with
    {
        State = marking.Answer == MarkingAnswer.CantTell ? TrainingState.Unusable : TrainingState.Marked,
        Marking = marking,
    };
}
