namespace Platform.Accounts.Contracts.Events;

public sealed record AgeChanged(Guid AccountId, DateTimeOffset? AdultAt, bool HasGuardian, int Version, bool HasNumber = true);
