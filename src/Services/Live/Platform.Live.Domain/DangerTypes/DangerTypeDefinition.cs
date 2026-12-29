using Platform.Domain;

namespace Platform.Live.Domain.DangerTypes;

public sealed record DangerText(string Name, string Warning, string? Several = null)
{
    internal IEnumerable<string> Spoken => Several is null ? [Warning] : [Warning, Several];
}

public sealed record DangerTypeDefinition
{
    public required string Key { get; init; }

    public bool Serious { get; init; }

    public bool Placed { get; init; }

    public bool Sized { get; init; }

    public bool ClosedByVisit { get; init; }

    public string? OverHole { get; init; }

    public TimeLimits? EndsAfterMinutes { get; init; }

    public TimeLimits? RecheckAfterHours { get; init; }

    public required IReadOnlyDictionary<string, DangerText> Texts { get; init; }

    public bool CanBeMuted => !Serious;

    public Result<Unit> Check(WarningWords words)
    {
        ArgumentNullException.ThrowIfNull(words);

        if (Key.Length == 0 || !Key.All(letter => char.IsAsciiLetterLower(letter) || letter == '_'))
        {
            return new Error(DangerTypeErrorCodes.WrongKey, ErrorKind.Invalid, "key");
        }

        if (EndsAfterMinutes?.AreComplete == false || RecheckAfterHours?.AreComplete == false)
        {
            return new Error(DangerTypeErrorCodes.WrongLimits, ErrorKind.Invalid, "key");
        }

        if (Texts.Count == 0 || Texts.Values.Any(text =>
            string.IsNullOrWhiteSpace(text.Name) || text.Spoken.Any(string.IsNullOrWhiteSpace)))
        {
            return new Error(DangerTypeErrorCodes.NoText, ErrorKind.Invalid, "texts");
        }

        return Texts.SelectMany(text => text.Value.Spoken.Prepend(text.Value.Name).Select(spoken => words.Check(text.Key, spoken)))
            .FirstOrDefault(checkedText => !checkedText.Succeeded) ?? Unit.Value;
    }
}
