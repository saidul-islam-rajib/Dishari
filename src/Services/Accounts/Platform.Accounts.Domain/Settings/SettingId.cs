using Platform.Domain;

namespace Platform.Accounts.Domain.Settings;

public readonly record struct SettingId(Guid Value) : IEntityId<SettingId>
{
    public static SettingId From(Guid value) => new(value);
}
