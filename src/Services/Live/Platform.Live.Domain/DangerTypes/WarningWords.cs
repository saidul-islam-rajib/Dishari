using Platform.Domain;

namespace Platform.Live.Domain.DangerTypes;

public sealed record WordingRules(int MostWords, IReadOnlyList<string> Refused);

public sealed class WarningWords(IReadOnlyDictionary<string, WordingRules> languages)
{
    public Result<Unit> Check(string language, string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        if (!languages.TryGetValue(language, out var rules))
        {
            return new Error(DangerTypeErrorCodes.NoText, ErrorKind.Invalid, "texts", Describe(language));
        }

        var used = string.Concat(text.Select(letter => char.IsWhiteSpace(letter) || char.IsPunctuation(letter) ? ' ' : letter))
            .Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var wrong = used.FirstOrDefault(word => rules.Refused.Contains(word, StringComparer.OrdinalIgnoreCase));

        if (used.Length > rules.MostWords)
        {
            return new Error(DangerTypeErrorCodes.TooManyWords, ErrorKind.Invalid, "texts", Describe(text));
        }

        return wrong is null
            ? Unit.Value
            : new Error(DangerTypeErrorCodes.RefusedWord, ErrorKind.Invalid, "texts", Describe(wrong));
    }

    private static Dictionary<string, object> Describe(string word) => new() { ["word"] = word };
}
