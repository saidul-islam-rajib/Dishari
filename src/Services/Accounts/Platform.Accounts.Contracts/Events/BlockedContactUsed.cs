namespace Platform.Accounts.Contracts.Events;

public sealed record BlockedContactUsed(Guid AccountId, Guid PreviousAccountId);
