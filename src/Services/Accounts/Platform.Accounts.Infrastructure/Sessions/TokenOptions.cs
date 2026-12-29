using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;

namespace Platform.Accounts.Infrastructure.Sessions;

public sealed class TokenOptions : IValidatableObject
{
    public const string Section = "Tokens";
    public const int EncryptionKeyBytes = 32;
    private const int SigningKeyBits = 256;

    [Required]
    public Uri? Issuer { get; set; }

    [MinLength(1)]
    public IList<string> SigningKeys { get; } = [];

    [MinLength(1)]
    public IList<string> EncryptionKeys { get; } = [];

    [Required]
    public TimeSpan? ReuseLeeway { get; set; }

    [Required]
    public TimeSpan? CleaningInterval { get; set; }

    [Required]
    public TimeSpan? KeepUsedFor { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (SigningKeys.Any(key => !IsSigningKey(key)))
        {
            yield return new ValidationResult("A signing key must be a P-256 private key.", [nameof(SigningKeys)]);
        }

        if (EncryptionKeys.Any(key => !IsEncryptionKey(key)))
        {
            yield return new ValidationResult($"A key needs {EncryptionKeyBytes} bytes.", [nameof(EncryptionKeys)]);
        }
    }

    internal static ECDsa ReadSigningKey(string key)
    {
        var signing = ECDsa.Create();
        signing.ImportPkcs8PrivateKey(Convert.FromBase64String(key), out _);
        return signing;
    }

    private static bool IsSigningKey(string key)
    {
        try
        {
            using var signing = ReadSigningKey(key);
            return signing.KeySize == SigningKeyBits;
        }
        catch (Exception exception) when (exception is FormatException or CryptographicException)
        {
            return false;
        }
    }

    private static bool IsEncryptionKey(string key)
    {
        var bytes = new byte[EncryptionKeyBytes + 1];
        return Convert.TryFromBase64String(key, bytes, out var length) && length == EncryptionKeyBytes;
    }
}
