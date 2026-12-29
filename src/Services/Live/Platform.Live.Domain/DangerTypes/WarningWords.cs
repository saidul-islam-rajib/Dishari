using Platform.Domain;

namespace Platform.Live.Domain.DangerTypes;

public sealed class WarningWords(IReadOnlyDictionary<string, IReadOnlyList<string>> refused)
{
    public Result<Unit> Check(string language, string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        if (!refused.TryGetValue(language, out var words))
        {
            return new Error(DangerTypeErrorCodes.NoText, ErrorKind.Invalid, "texts", Describe(language));
        }

        var used = string.Concat(text.Select(letter => char.IsWhiteSpace(letter) || char.IsPunctuation(letter) ? ' ' : letter))
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .FirstOrDefault(word => words.Contains(word, StringComparer.OrdinalIgnoreCase));

        return used is null
            ? Unit.Value
            : new Error(DangerTypeErrorCodes.RefusedWord, ErrorKind.Invalid, "texts", Describe(used));
    }

    private static Dictionary<string, object> Describe(string word) => new() { ["word"] = word };
}
