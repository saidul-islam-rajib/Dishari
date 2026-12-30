namespace Platform.Payments.Contracts.Events;

public sealed record ChargeSettled(string Kind, Guid OrderId, Guid PayerId, long Paisa, string Way, DateTimeOffset SettledAt);

public sealed record ChargeRefused(string Kind, Guid OrderId, Guid PayerId, DateTimeOffset RefusedAt);
