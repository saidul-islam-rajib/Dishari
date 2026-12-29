namespace Platform.Accounts.Contracts.Events;

public sealed record BlockedNumberUsed(Guid AccountId, Guid PreviousAccountId);
