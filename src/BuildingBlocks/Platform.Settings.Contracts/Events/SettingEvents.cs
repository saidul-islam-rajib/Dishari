namespace Platform.Settings.Contracts.Events;

public sealed record SettingsDeclared(string Service, IReadOnlyList<DeclaredSetting> Settings);
