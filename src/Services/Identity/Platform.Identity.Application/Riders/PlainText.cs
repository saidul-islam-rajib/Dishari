using System.Globalization;
using System.Text;

namespace Platform.Identity.Application.Riders;

public static class PlainText
{
    public static string Clean(string? text) =>
        string.Join(' ', (text ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    public static string Compare(string? text) => string.Concat((text ?? string.Empty)
        .Normalize(NormalizationForm.FormKC)
        .Where(character => char.GetUnicodeCategory(character) is not UnicodeCategory.DashPunctuation
            && !char.IsWhiteSpace(character) && character is not ('.' or '/'))
        .Select(UsePlainDigit))
        .ToUpperInvariant();

    public static string UsePlainDigits(string? text) => string.Concat((text ?? string.Empty).Select(UsePlainDigit));

    private static char UsePlainDigit(char character) =>
        CharUnicodeInfo.GetDecimalDigitValue(character) is var digit and >= 0 ? (char)('0' + digit) : character;
}
