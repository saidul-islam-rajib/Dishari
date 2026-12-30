namespace Platform.Support.Contracts.Events;

public sealed record TicketAnswered(Guid TicketId, Guid AccountId, DateTimeOffset At);
