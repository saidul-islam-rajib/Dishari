using Platform.Accounts.Domain.Settings;

namespace Platform.Accounts.Application.Settings;

public sealed record SettingView(
    string Key,
    string Service,
    SettingRules Rules,
    string Value,
    string DefaultValue,
    SettingAudience Audience,
    IReadOnlyDictionary<string, SettingText> Texts,
    int Version,
    DateTimeOffset ChangedAt)
{
    public static SettingView From(Setting setting)
    {
        ArgumentNullException.ThrowIfNull(setting);

        return new SettingView(
            setting.Key,
            setting.Service,
            setting.Rules,
            setting.Value,
            setting.DefaultValue,
            setting.Audience,
            setting.Texts,
            setting.Version,
            setting.ChangedAt);
    }
}
