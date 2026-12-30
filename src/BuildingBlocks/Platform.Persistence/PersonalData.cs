using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text;
using Platform.Application;

namespace Platform.Persistence;

public sealed class PersonalDataOptions : IValidatableObject
{
    public const string Section = "PersonalData";
    public const int KeyBytes = 32;

    [Required]
    public string CurrentKey { get; set; } = string.Empty;

    [Required]
    public string IndexKey { get; set; } = string.Empty;

    public IDictionary<string, string> Keys { get; } = new Dictionary<string, string>();

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!Keys.ContainsKey(CurrentKey))
        {
            yield return new ValidationResult("The current key is not in the list.", [nameof(CurrentKey)]);
        }

        if (!IsKey(IndexKey))
        {
            yield return new ValidationResult($"A key needs {KeyBytes} bytes.", [nameof(IndexKey)]);
        }

        foreach (var (name, key) in Keys)
        {
            if (!IsKey(key) || Encoding.UTF8.GetByteCount(name) > byte.MaxValue)
            {
                yield return new ValidationResult($"A key needs {KeyBytes} bytes.", [$"{nameof(Keys)}:{name}"]);
            }
        }
    }

    private static bool IsKey(string text)
    {
        var bytes = new byte[KeyBytes + 1];
        return Convert.TryFromBase64String(text, bytes, out var length) && length == KeyBytes;
    }
}

public sealed class PersonalData : IPersonalData
{
    private static readonly int _nonceLength = AesGcm.NonceByteSizes.MaxSize;
    private static readonly int _tagLength = AesGcm.TagByteSizes.MaxSize;
    private readonly Dictionary<string, byte[]> _keys;
    private readonly byte[] _currentName;
    private readonly byte[] _currentKey;
    private readonly byte[] _indexKey;

    public PersonalData(PersonalDataOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _keys = options.Keys.ToDictionary(key => key.Key, key => Convert.FromBase64String(key.Value));
        _currentName = Encoding.UTF8.GetBytes(options.CurrentKey);
        _currentKey = _keys[options.CurrentKey];
        _indexKey = Convert.FromBase64String(options.IndexKey);
    }

    public byte[] Protect(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return ProtectBytes(Encoding.UTF8.GetBytes(text));
    }

    public byte[] ProtectBytes(ReadOnlySpan<byte> plain)
    {
        var nameEnd = 1 + _currentName.Length;
        var content = new byte[nameEnd + _nonceLength + _tagLength + plain.Length];
        content[0] = (byte)_currentName.Length;
        _currentName.CopyTo(content, 1);
        var nonce = content.AsSpan(nameEnd, _nonceLength);
        RandomNumberGenerator.Fill(nonce);
        using var cipher = new AesGcm(_currentKey, _tagLength);
        cipher.Encrypt(
            nonce,
            plain,
            content.AsSpan(nameEnd + _nonceLength + _tagLength),
            content.AsSpan(nameEnd + _nonceLength, _tagLength),
            content.AsSpan(0, nameEnd));
        return content;
    }

    public string Reveal(byte[] content) => Encoding.UTF8.GetString(RevealBytes(content));

    public byte[] RevealBytes(byte[] content)
    {
        ArgumentNullException.ThrowIfNull(content);
        var nameEnd = 1 + content.FirstOrDefault();
        var length = content.Length - nameEnd - _nonceLength - _tagLength;

        if (length < 0 || !_keys.TryGetValue(Encoding.UTF8.GetString(content, 1, nameEnd - 1), out var key))
        {
            throw new CryptographicException("The content was protected with an unknown key.");
        }

        var plain = new byte[length];
        using var cipher = new AesGcm(key, _tagLength);
        cipher.Decrypt(
            content.AsSpan(nameEnd, _nonceLength),
            content.AsSpan(nameEnd + _nonceLength + _tagLength),
            content.AsSpan(nameEnd + _nonceLength, _tagLength),
            plain,
            content.AsSpan(0, nameEnd));
        return plain;
    }

    public byte[] Index(string text) => HMACSHA256.HashData(_indexKey, Encoding.UTF8.GetBytes(text));
}
