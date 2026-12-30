using System.Reflection;
using Platform.Dangers.Catalog;
using Platform.Evidence.Application.Models;
using Platform.Evidence.Application.Training;
using Platform.Evidence.Domain.Training;

namespace Platform.Evidence.Infrastructure.Training;

public sealed record TrainingFile
{
    private const string Resource = "training.json";

    public required RoadGrid Squares { get; init; }

    public required ModelPackageLimits Packages { get; init; }

    public required int MostBoxes { get; init; }

    public required double SmallestSide { get; init; }

    public required IReadOnlyList<string> Dangers { get; init; }

    public required IReadOnlyList<MarkingChoice> Lookalikes { get; init; }

    public required IReadOnlyList<MarkingChoice> Lights { get; init; }

    public required IReadOnlyList<MarkingChoice> Weathers { get; init; }

    public required IReadOnlyList<MarkingChoice> Hindrances { get; init; }

    public required GuideFile Guide { get; init; }

    public static TrainingFile Read() => CatalogFiles.Read<TrainingFile>(Assembly.GetExecutingAssembly(), Resource);

    public MarkingChoices ToChoices(IDangerTypeCatalog types)
    {
        ArgumentNullException.ThrowIfNull(types);
        return new MarkingChoices(
            MostBoxes, SmallestSide, [.. Dangers.Select(key => Find(types, key))], Lookalikes, Lights, Weathers, Hindrances);
    }

    public static MarkRules ToRules(MarkingChoices choices)
    {
        ArgumentNullException.ThrowIfNull(choices);
        return new MarkRules(
            new MarkNames(
                KeysOf([.. choices.Dangers, .. choices.Lookalikes]),
                KeysOf(choices.Lights),
                KeysOf(choices.Weathers),
                KeysOf(choices.Hindrances)),
            choices.MostBoxes,
            choices.SmallestSide);
    }

    private static HashSet<string> KeysOf(IReadOnlyList<MarkingChoice> choices) =>
        choices.Select(choice => choice.Key).ToHashSet(StringComparer.Ordinal);

    private static MarkingChoice Find(IDangerTypeCatalog types, string key) =>
        types.All.SingleOrDefault(type => type.Key == key) is { } type
            ? new MarkingChoice(key, type.Texts.ToDictionary(text => text.Key, text => new ChoiceText(text.Value.Name)))
            : throw new InvalidOperationException($"The danger type {key} of {Resource} is unknown.");
}
