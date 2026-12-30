namespace Platform.Payments.Contracts.Events;

public sealed record EarnerFineTaken(Guid FineId, Guid EarnerId, long Paisa, DateTimeOffset TakenAt);
