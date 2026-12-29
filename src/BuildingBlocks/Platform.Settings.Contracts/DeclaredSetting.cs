namespace Platform.Settings.Contracts;

public enum DeclaredKind
{
    Switch,
    WholeNumber,
    Number,
    Text,
    Choice,
}

public enum DeclaredAudience
{
    Services,
    Everyone,
}

public sealed record DeclaredText(string Name, string Help);

public sealed record DeclaredSetting(
    string Key,
    DeclaredKind Kind,
    string Default,
    DeclaredAudience Audience,
    IReadOnlyDictionary<string, DeclaredText> Texts,
    decimal? Minimum = null,
    decimal? Maximum = null,
    int? MaximumLength = null,
    IReadOnlyList<string>? Choices = null,
    bool MayBeEmpty = false);
