using Platform.Domain;

namespace Platform.Accounts.Domain.Settings;

public sealed record SettingChanged(Setting Setting, int Version, string Value, ChangeStamp Stamp)
    : DomainEvent(Stamp.Id, Stamp.At);
