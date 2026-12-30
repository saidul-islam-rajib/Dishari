namespace Platform.Orders.Contracts.Events;

public sealed record ChargeWanted(string Kind, Guid OrderId, Guid PayerId, long Paisa, DateTimeOffset LastMoment);

public sealed record ChargeWithdrawn(string Kind, Guid OrderId, Guid PayerId);
