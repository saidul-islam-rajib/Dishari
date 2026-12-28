namespace Platform.Domain;

public abstract record DomainEvent(Guid EventId, DateTimeOffset OccurredAt) : IDomainEvent;
