namespace Platform.Accounts.Contracts.Events;

public sealed record MembershipChanged(Guid AccountId, string Type, bool Approved, DateTimeOffset ChangedAt);
