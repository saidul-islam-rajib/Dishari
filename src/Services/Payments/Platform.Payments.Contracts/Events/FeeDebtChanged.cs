namespace Platform.Payments.Contracts.Events;

public sealed record FeeDebtChanged(Guid EarnerId, bool IsOver, DateTimeOffset ChangedAt);
