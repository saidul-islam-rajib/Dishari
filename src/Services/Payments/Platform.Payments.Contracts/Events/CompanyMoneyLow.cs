namespace Platform.Payments.Contracts.Events;

public sealed record CompanyMoneyLow(bool IsLow, DateTimeOffset ChangedAt);
