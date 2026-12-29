namespace Platform.Settings.Contracts.Events;

public sealed record SettingsDeclared(string Service, IReadOnlyList<DeclaredSetting> Settings);

public sealed record SettingValueChanged(string Service, string Key, string Value, int Version);
