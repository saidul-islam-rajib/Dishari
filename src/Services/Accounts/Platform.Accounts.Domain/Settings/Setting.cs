using Platform.Domain;

namespace Platform.Accounts.Domain.Settings;

public sealed class Setting : AggregateRoot<SettingId>
{
    private Setting(SettingId id, string service, SettingDefinition definition)
        : base(id)
    {
        Service = service;
        Key = definition.Key.Value;
        Rules = definition.Rules;
        DefaultValue = definition.DefaultValue;
        Value = definition.DefaultValue;
        Audience = definition.Audience;
        Texts = definition.Texts;
    }

    private Setting()
    {
    }

    public string Service { get; private set; } = string.Empty;

    public string Key { get; private set; } = string.Empty;

    public SettingRules Rules { get; private set; } = new(SettingKind.Switch);

    public string DefaultValue { get; private set; } = string.Empty;

    public string Value { get; private set; } = string.Empty;

    public SettingAudience Audience { get; private set; }

    public IReadOnlyDictionary<string, SettingText> Texts { get; private set; } = new Dictionary<string, SettingText>();

    public int Version { get; private set; }

    public DateTimeOffset ChangedAt { get; private set; }

    public static Setting Define(SettingDefinition definition, string service, ChangeStamp stamp)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(stamp);
        var setting = new Setting(new SettingId(stamp.Id), service, definition);
        setting.Record(stamp);
        return setting;
    }

    public Result<Unit> Redefine(SettingDefinition definition, string service, ChangeStamp stamp)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(stamp);

        if (service != Service)
        {
            return new Error(SettingErrorCodes.OwnedByAnotherService, ErrorKind.Conflict, "key");
        }

        var followedDefault = Value == DefaultValue;
        var audienceChanged = Audience != definition.Audience;
        var value = followedDefault || !definition.Rules.Check(Value).Succeeded ? definition.DefaultValue : Value;
        Rules = definition.Rules;
        DefaultValue = definition.DefaultValue;
        Audience = definition.Audience;
        Texts = definition.Texts;

        if (value != Value || audienceChanged)
        {
            Value = value;
            Record(stamp);
        }

        return Unit.Value;
    }

    public Result<Unit> Change(string? value, ChangeStamp stamp)
    {
        ArgumentNullException.ThrowIfNull(stamp);
        var accepted = Rules.Check(value);

        if (!accepted.Succeeded)
        {
            return Result.Failure<Unit>(accepted.Errors);
        }

        if (accepted.Value == Value)
        {
            return new Error(SettingErrorCodes.Unchanged, ErrorKind.Conflict, "value");
        }

        Value = accepted.Value;
        Record(stamp);
        return Unit.Value;
    }

    private void Record(ChangeStamp stamp)
    {
        Version++;
        ChangedAt = stamp.At;
        Raise(new SettingChanged(this, Version, Value, stamp));
    }
}
