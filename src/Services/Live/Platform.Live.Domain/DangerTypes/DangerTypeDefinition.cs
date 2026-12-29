using Platform.Domain;

namespace Platform.Live.Domain.DangerTypes;

public sealed record DangerText(string Name, string Warning);

public sealed record TimeLimits(int Default, int Minimum, int Maximum)
{
    public bool AreComplete => Minimum > 0 && Minimum <= Default && Default <= Maximum;

    public bool Allow(int value) => value >= Minimum && value <= Maximum;
}

public sealed record DangerTypeDefinition
{
    public required string Key { get; init; }

    public bool Serious { get; init; }

    public bool Placed { get; init; }

    public bool Sized { get; init; }

    public bool ClosedByVisit { get; init; }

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
            string.IsNullOrWhiteSpace(text.Name) || string.IsNullOrWhiteSpace(text.Warning)))
        {
            return new Error(DangerTypeErrorCodes.NoText, ErrorKind.Invalid, "texts");
        }

        return Texts.Select(text => words.Check(text.Key, text.Value.Warning))
            .FirstOrDefault(checkedText => !checkedText.Succeeded) ?? Unit.Value;
    }
}
