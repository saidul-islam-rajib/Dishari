using System.Security.Cryptography;
using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Domain.Phones;
using Platform.Domain;

namespace Platform.Accounts.Domain.QuickKeys;

public readonly record struct QuickKeyId(Guid Value) : IEntityId<QuickKeyId>
{
    public static QuickKeyId From(Guid value) => new(value);
}

public static class QuickKeyErrorCodes
{
    public const string Unknown = "quick_keys.unknown";
    public const string WrongKey = "quick_keys.wrong_key";
    public const string WrongAnswer = "quick_keys.wrong_answer";
    public const string SwitchedOff = "quick_keys.switched_off";
}

public sealed class QuickKey : AggregateRoot<QuickKeyId>
{
    private const int QuestionBytes = 32;

    private QuickKey(QuickKeyId id, AccountId accountId, PhoneId phoneId, byte[] publicKey, DateTimeOffset now)
        : base(id)
    {
        AccountId = accountId;
        PhoneId = phoneId;
        PublicKey = publicKey;
        CreatedAt = now;
    }

    private QuickKey()
    {
    }

    public AccountId AccountId { get; private set; }

    public PhoneId PhoneId { get; private set; }

    public byte[] PublicKey { get; private set; } = [];

    public byte[]? Question { get; private set; }

    public DateTimeOffset? QuestionEndsAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? LastUsedAt { get; private set; }

    public static Result<QuickKey> Create(
        QuickKeyId id,
        AccountId accountId,
        PhoneId phoneId,
        byte[]? publicKey,
        DateTimeOffset now)
    {
        using var read = Read(publicKey ?? []);
        return read is null
            ? new Error(QuickKeyErrorCodes.WrongKey, ErrorKind.Invalid, "publicKey")
            : new QuickKey(id, accountId, phoneId, publicKey!, now);
    }

    public byte[] Ask(TimeSpan lifetime, DateTimeOffset now)
    {
        Question = RandomNumberGenerator.GetBytes(QuestionBytes);
        QuestionEndsAt = now + lifetime;
        return Question;
    }

    public Result<Unit> Answer(byte[]? answer, DateTimeOffset now)
    {
        var question = now < QuestionEndsAt ? Question : null;
        Question = null;
        QuestionEndsAt = null;
        using var key = Read(PublicKey);

        if (question is null
            || key?.VerifyData(question, answer ?? [], HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence) != true)
        {
            return new Error(QuickKeyErrorCodes.WrongAnswer, ErrorKind.Invalid, "answer");
        }

        LastUsedAt = now;
        return Unit.Value;
    }

    private static ECDsa? Read(byte[] publicKey)
    {
        var key = ECDsa.Create();

        try
        {
            key.ImportSubjectPublicKeyInfo(publicKey, out var length);

            if (length == publicKey.Length
                && key.ExportParameters(includePrivateParameters: false).Curve.Oid.Value == ECCurve.NamedCurves.nistP256.Oid.Value)
            {
                return key;
            }
        }
        catch (CryptographicException)
        {
            key.Dispose();
            return null;
        }

        key.Dispose();
        return null;
    }
}
