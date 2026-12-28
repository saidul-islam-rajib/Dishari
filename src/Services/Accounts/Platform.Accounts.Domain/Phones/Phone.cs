using Platform.Domain;

namespace Platform.Accounts.Domain.Phones;

public readonly record struct PhoneId(Guid Value) : IEntityId<PhoneId>
{
    public static PhoneId From(Guid value) => new(value);
}

public enum PhoneSystem
{
    Android,
    IPhone,
}

public sealed class Phone : AggregateRoot<PhoneId>
{
    private Phone(PhoneId id, InstallId installId, PhoneSecret secret, DateTimeOffset now)
        : base(id)
    {
        ArgumentNullException.ThrowIfNull(installId);
        ArgumentNullException.ThrowIfNull(secret);
        InstallId = installId.Value;
        SecretHash = secret.Hash();
        FirstSeenAt = now;
    }

    private Phone()
    {
    }

    public Guid InstallId { get; private set; }

    public byte[] SecretHash { get; private set; } = [];

    public PhoneSystem System { get; private set; }

    public string AppVersion { get; private set; } = string.Empty;

    public DateTimeOffset FirstSeenAt { get; private set; }

    public DateTimeOffset LastSeenAt { get; private set; }

    public static Phone Register(
        PhoneId id,
        InstallId installId,
        PhoneSecret secret,
        PhoneSystem system,
        AppVersion appVersion,
        DateTimeOffset now)
    {
        var phone = new Phone(id, installId, secret, now);
        phone.Remember(system, appVersion, now);
        return phone;
    }

    public bool Recognises(string? secret) => Platform.Domain.SecretHash.Matches(SecretHash, secret);

    public Result<Unit> Return(string? secret, PhoneSystem system, AppVersion appVersion, DateTimeOffset now)
    {
        if (!Recognises(secret) || system != System)
        {
            return new Error(PhoneErrorCodes.InstallIdInUse, ErrorKind.Conflict, "installId");
        }

        Remember(system, appVersion, now);
        return Unit.Value;
    }

    private void Remember(PhoneSystem system, AppVersion appVersion, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(appVersion);
        System = system;
        AppVersion = appVersion.ToString();
        LastSeenAt = now;
    }
}
