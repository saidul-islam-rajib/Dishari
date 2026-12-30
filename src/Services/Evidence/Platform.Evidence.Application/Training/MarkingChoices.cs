using Platform.Application;
using Platform.Domain;
using Platform.Evidence.Application.Access;

namespace Platform.Evidence.Application.Training;

public sealed record ChoiceText(string Name);

public sealed record MarkingChoice(string Key, IReadOnlyDictionary<string, ChoiceText> Texts);

public sealed record MarkingChoices(
    int MostBoxes,
    double SmallestSide,
    IReadOnlyList<MarkingChoice> Dangers,
    IReadOnlyList<MarkingChoice> Lookalikes,
    IReadOnlyList<MarkingChoice> Lights,
    IReadOnlyList<MarkingChoice> Weathers,
    IReadOnlyList<MarkingChoice> Hindrances);

public sealed record ReadMarkingChoices : IQuery<MarkingChoices>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.MarkPictures);
}

public sealed class ReadMarkingChoicesHandler(MarkingChoices choices) : IRequestHandler<ReadMarkingChoices, MarkingChoices>
{
    public Task<Result<MarkingChoices>> HandleAsync(ReadMarkingChoices request, CancellationToken cancellationToken) =>
        Task.FromResult<Result<MarkingChoices>>(choices);
}
