namespace Platform.Accounts.Contracts.Events;

public sealed record ConsentChanged(Guid AccountId, string Key, int Version, bool Accepted, DateTimeOffset AnsweredAt);
