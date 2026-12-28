using System.Text.RegularExpressions;
using Platform.Domain;

namespace Platform.Accounts.Domain.Settings;

public sealed partial record SettingKey : SingleValue<string>
{
    public const int MaximumLength = 120;

    private SettingKey(string value)
        : base(value)
    {
    }

    public static Result<SettingKey> Create(string? value) =>
        value is { Length: <= MaximumLength } && KeyPattern().IsMatch(value)
            ? new SettingKey(value)
            : new Error(SettingErrorCodes.WrongKey, ErrorKind.Invalid, "key");

    [GeneratedRegex(@"\A[a-z][a-z0-9_]*(\.[a-z][a-z0-9_]*)+\z")]
    private static partial Regex KeyPattern();
}
