using System.Buffers;
using System.Security.Cryptography;

namespace Platform.Payments.Application.Bank;

public sealed class References(IBankRules rules)
{
    private const string Letters = "ACDEFGHJKMNPQRTUVWXY34679";
    private const int Length = 8;
    private const int SkippedWeight = 5;

    private static readonly SearchValues<char> _letters = SearchValues.Create(Letters);

    public string Next()
    {
        var body = RandomNumberGenerator.GetString(Letters, Length - 1);
        return $"{rules.ReferencePrefix}{body}{CheckOf(body)}";
    }

    public IReadOnlyList<string> FindIn(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var plain = string.Concat(text.Where(char.IsAsciiLetterOrDigit)).ToUpperInvariant();
        var found = new HashSet<string>();

        for (var at = plain.IndexOf(rules.ReferencePrefix, StringComparison.Ordinal);
            at >= 0;
            at = plain.IndexOf(rules.ReferencePrefix, at + 1, StringComparison.Ordinal))
        {
            var start = at + rules.ReferencePrefix.Length;

            if (start + Length <= plain.Length && IsRight(plain.AsSpan(start, Length)))
            {
                found.Add(plain[at..(start + Length)]);
            }
        }

        return [.. found];
    }

    private static bool IsRight(ReadOnlySpan<char> code) =>
        code.IndexOfAnyExcept(_letters) < 0 && CheckOf(code[..^1]) == code[^1];

    private static char CheckOf(ReadOnlySpan<char> body)
    {
        var sum = 0;

        for (var index = 0; index < body.Length; index++)
        {
            sum += Letters.IndexOf(body[index], StringComparison.Ordinal) * (index + 1 < SkippedWeight ? index + 1 : index + 2);
        }

        return Letters[sum % Letters.Length];
    }
}
