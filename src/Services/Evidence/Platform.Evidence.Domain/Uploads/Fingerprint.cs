using System.Security.Cryptography;

namespace Platform.Evidence.Domain.Uploads;

public static class Fingerprint
{
    public const int Length = SHA256.HashSizeInBytes * 2;

    public static bool IsValid(string? text) =>
        text?.Length == Length && text.All(char.IsAsciiHexDigitLower);

    public static async Task<string> OfAsync(Stream content, CancellationToken cancellationToken) =>
        Convert.ToHexStringLower(await SHA256.HashDataAsync(content, cancellationToken));

    public static string OfParts(IEnumerable<string> parts) =>
        Convert.ToHexStringLower(SHA256.HashData([.. parts.SelectMany(Convert.FromHexString)]));
}
