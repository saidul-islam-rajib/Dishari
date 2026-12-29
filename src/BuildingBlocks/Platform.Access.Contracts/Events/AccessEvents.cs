namespace Platform.Access.Contracts.Events;

public sealed record RightsDeclared(string Service, IReadOnlyList<string> Permissions);

public sealed record HeldRole(bool HoldsAll, IReadOnlyList<string> Permissions, IReadOnlyList<Guid> Accounts);

public sealed record StaffRightsChanged(long Version, IReadOnlyList<HeldRole> Roles);

public sealed record ActionRecorded(
    Guid Id,
    DateTimeOffset At,
    Guid By,
    string Action,
    string Target,
    string? Reason,
    IReadOnlyList<string> Failures);

public sealed record SessionClosed(Guid SessionId, Guid AccountId, DateTimeOffset ClosedAt);
