namespace Platform.Payments.Contracts.Events;

public sealed record CompanyAccountChanged(bool IsReady, DateTimeOffset ChangedAt);
