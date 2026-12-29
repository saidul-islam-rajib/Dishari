namespace Platform.Accounts.Contracts.Events;

public sealed record AccountDeleted(Guid AccountId, DateTimeOffset DeletedAt);
