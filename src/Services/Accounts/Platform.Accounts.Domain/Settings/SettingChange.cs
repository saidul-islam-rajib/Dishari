using Platform.Domain;

namespace Platform.Accounts.Domain.Settings;

public readonly record struct SettingChangeId(Guid Value) : IEntityId<SettingChangeId>
{
    public static SettingChangeId From(Guid value) => new(value);
}

public sealed class SettingChange : Entity<SettingChangeId>
{
    public SettingChange(SettingId settingId, int version, string value, ChangeStamp stamp)
        : base(new SettingChangeId(stamp?.Id ?? Guid.Empty))
    {
        ArgumentNullException.ThrowIfNull(stamp);
        SettingId = settingId;
        Version = version;
        Value = value;
        ChangedAt = stamp.At;
        ChangedBy = stamp.By;
        Reason = stamp.Reason;
        Undoes = stamp.Undoes;
    }

    private SettingChange()
    {
    }

    public SettingId SettingId { get; private set; }

    public int Version { get; private set; }

    public string Value { get; private set; } = string.Empty;

    public DateTimeOffset ChangedAt { get; private set; }

    public Guid? ChangedBy { get; private set; }

    public string? Reason { get; private set; }

    public int? Undoes { get; private set; }
}
