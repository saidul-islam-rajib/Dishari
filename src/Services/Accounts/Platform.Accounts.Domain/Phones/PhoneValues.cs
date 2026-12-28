using System.Buffers.Text;
using System.Globalization;
using Platform.Domain;

namespace Platform.Accounts.Domain.Phones;

public sealed record InstallId : SingleValue<Guid>
{
    private const int RandomVersion = 4;

    private InstallId(Guid value)
        : base(value)
    {
    }

    public static Result<InstallId> Create(string? value) =>
        Guid.TryParse(value, out var id)
        && id.Version == RandomVersion
        && string.Equals(id.ToString(), value, StringComparison.OrdinalIgnoreCase)
            ? new InstallId(id)
            : new Error(PhoneErrorCodes.WrongInstallId, ErrorKind.Invalid, "installId");
}

public sealed record PhoneSecret : SingleValue<string>
{
    private const int Bytes = 32;

    private PhoneSecret(string value)
        : base(value)
    {
    }

    public static Result<PhoneSecret> Create(string? value) =>
        value is not null && Base64Url.IsValid(value, out var length) && length == Bytes
            ? new PhoneSecret(value)
            : new Error(PhoneErrorCodes.WrongSecret, ErrorKind.Invalid, "secret");

    public byte[] Hash() => SecretHash.Of(Value);

    protected override string Describe() => nameof(PhoneSecret);
}

public sealed record AppVersion : IComparable<AppVersion>
{
    private const int Parts = 3;

    private readonly Version _value;

    private AppVersion(Version value) => _value = value;

    public static Result<AppVersion> Create(string? value) =>
        value?.Split('.') is { Length: Parts } parts
        && parts.All(part => int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out _))
            ? new AppVersion(Version.Parse(value))
            : new Error(PhoneErrorCodes.WrongAppVersion, ErrorKind.Invalid, "appVersion");

    public static bool operator <(AppVersion left, AppVersion right) => left.CompareTo(right) < 0;

    public static bool operator >(AppVersion left, AppVersion right) => left.CompareTo(right) > 0;

    public static bool operator <=(AppVersion left, AppVersion right) => left.CompareTo(right) <= 0;

    public static bool operator >=(AppVersion left, AppVersion right) => left.CompareTo(right) >= 0;

    public int CompareTo(AppVersion? other) => _value.CompareTo(other?._value);

    public override string ToString() => _value.ToString();
}
