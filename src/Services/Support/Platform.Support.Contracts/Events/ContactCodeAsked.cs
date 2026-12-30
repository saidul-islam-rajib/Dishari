namespace Platform.Support.Contracts.Events;

public sealed record ContactCodeAsked(Guid ContactId, DateTimeOffset AskedAt);
