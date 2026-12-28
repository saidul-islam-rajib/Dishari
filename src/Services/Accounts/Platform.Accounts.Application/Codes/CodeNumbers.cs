using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Platform.Accounts.Application.Codes;

public static class CodeNumbers
{
    private const string Digits = "0123456789";

    public static string Create(int digits) => RandomNumberGenerator.GetString(Digits, digits);

    public static bool AreEqual(string expected, string? entered) => CryptographicOperations.FixedTimeEquals(
        Encoding.UTF8.GetBytes(expected),
        Encoding.UTF8.GetBytes(UsePlainDigits(entered)));

    private static string UsePlainDigits(string? text) => string.Concat((text ?? string.Empty)
        .Where(character => !char.IsWhiteSpace(character))
        .Select(character => CharUnicodeInfo.GetDecimalDigitValue(character) is var digit and >= 0
            ? Digits[digit]
            : character));
}
