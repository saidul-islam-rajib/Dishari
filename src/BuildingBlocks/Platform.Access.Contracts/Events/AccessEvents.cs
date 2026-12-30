namespace Platform.Access.Contracts.Events;

public sealed record RightsDeclared(string Service, IReadOnlyList<string> Permissions);

public sealed record ActionRecorded(
    Guid Id,
    DateTimeOffset At,
    Guid By,
    string Action,
    string Target,
    string? Reason,
    IReadOnlyList<string> Failures);
