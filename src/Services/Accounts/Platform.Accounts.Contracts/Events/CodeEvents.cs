namespace Platform.Accounts.Contracts.Events;

public sealed record CodeSendingAsked(Guid RequestId, string Channel);
