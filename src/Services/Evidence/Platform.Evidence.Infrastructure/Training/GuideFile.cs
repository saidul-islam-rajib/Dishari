using Platform.Evidence.Application.Training;

namespace Platform.Evidence.Infrastructure.Training;

public sealed record GuideEntry(IReadOnlyDictionary<string, GuideText> Texts, OfficialWord? Word = null);

public sealed record GuideFile(
    IReadOnlyList<GuideSource> Sources,
    SizeGuide Sizes,
    IReadOnlyList<MarkingChoice> Ignored,
    IReadOnlyDictionary<string, GuideEntry> Entries)
{
    public MarkingGuide ToGuide(MarkingChoices choices)
    {
        ArgumentNullException.ThrowIfNull(choices);
        GuideKind[] kinds =
        [
            .. choices.Dangers.Select(choice => Describe(choice, GuideGroup.Danger)),
            .. choices.Lookalikes.Select(choice => Describe(choice, GuideGroup.Lookalike)),
            .. Ignored.Select(choice => Describe(choice, GuideGroup.Ignored)),
        ];

        if (Entries.Keys.Except(kinds.Select(kind => kind.Key)).FirstOrDefault() is { } unknown)
        {
            throw new InvalidOperationException($"The guide explains {unknown}, which nobody can mark.");
        }

        Check(Sizes.Source);
        return new MarkingGuide(Sources, Sizes, kinds);
    }

    private GuideKind Describe(MarkingChoice choice, GuideGroup group)
    {
        if (!Entries.TryGetValue(choice.Key, out var entry))
        {
            throw new InvalidOperationException($"The guide doesn't explain {choice.Key}.");
        }

        if (entry.Word is { } word)
        {
            Check(word.Source);
        }

        return new GuideKind(choice.Key, group, choice.Texts, entry.Texts, entry.Word);
    }

    private void Check(string source)
    {
        if (Sources.All(known => known.Key != source))
        {
            throw new InvalidOperationException($"The guide names the unknown source {source}.");
        }
    }
}
