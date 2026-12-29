using System.Security.Cryptography;
using System.Text;

namespace Platform.Domain;

public static class SecretHash
{
    public static byte[] Of(string secret)
    {
        ArgumentException.ThrowIfNullOrEmpty(secret);
        return SHA256.HashData(Encoding.UTF8.GetBytes(secret));
    }

    public static bool Matches(ReadOnlySpan<byte> hash, string? secret) =>
        !string.IsNullOrEmpty(secret) && CryptographicOperations.FixedTimeEquals(hash, Of(secret));
}
