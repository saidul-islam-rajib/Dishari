using Platform.Domain;

namespace Platform.Accounts.Domain.Settings;

public sealed record SettingDefinition
{
    private SettingDefinition(
        SettingKey key,
        SettingRules rules,
        string defaultValue,
        SettingAudience audience,
        IReadOnlyDictionary<string, SettingText> texts)
    {
        Key = key;
        Rules = rules;
        DefaultValue = defaultValue;
        Audience = audience;
        Texts = texts;
    }

    public SettingKey Key { get; }

    public SettingRules Rules { get; }

    public string DefaultValue { get; }

    public SettingAudience Audience { get; }

    public IReadOnlyDictionary<string, SettingText> Texts { get; }

    public static Result<SettingDefinition> Create(
        string? key,
        SettingRules rules,
        string? defaultValue,
        SettingAudience audience,
        IReadOnlyDictionary<string, SettingText> texts)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(texts);
        var settingKey = SettingKey.Create(key);

        if (!settingKey.Succeeded)
        {
            return Result.Failure<SettingDefinition>(settingKey.Errors);
        }

        if (!rules.AreComplete())
        {
            return new Error(SettingErrorCodes.WrongLimits, ErrorKind.Invalid, "rules");
        }

        var value = rules.Check(defaultValue);

        return value.Succeeded
            ? new SettingDefinition(settingKey.Value, rules, value.Value, audience, texts)
            : Result.Failure<SettingDefinition>(value.Errors);
    }
}

public sealed record SettingText(string Name, string Help);
