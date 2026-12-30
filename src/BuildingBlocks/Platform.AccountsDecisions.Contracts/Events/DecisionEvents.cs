namespace Platform.AccountsDecisions.Contracts.Events;

public sealed record HeldRole(bool HoldsAll, IReadOnlyList<string> Permissions, IReadOnlyList<Guid> Accounts);

public sealed record StaffRightsChanged(long Version, IReadOnlyList<HeldRole> Roles);

public sealed record SettingValueChanged(string Service, string Key, string Value, int Version);

public sealed record SessionClosed(Guid SessionId, Guid AccountId, DateTimeOffset ClosedAt);
