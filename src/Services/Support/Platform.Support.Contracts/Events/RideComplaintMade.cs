namespace Platform.Support.Contracts.Events;

public sealed record RideComplaintMade(Guid TicketId, Guid TripId, Guid AccountId, bool IsSerious, DateTimeOffset At);
