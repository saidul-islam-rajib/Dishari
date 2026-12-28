namespace Platform.Accounts.Contracts.Events;

public sealed record SessionClosed(Guid SessionId, Guid AccountId, DateTimeOffset ClosedAt);
