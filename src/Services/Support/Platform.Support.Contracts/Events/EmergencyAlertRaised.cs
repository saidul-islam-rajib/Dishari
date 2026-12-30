namespace Platform.Support.Contracts.Events;

public sealed record EmergencyAlertRaised(Guid AlertId, Guid AccountId, DateTimeOffset RaisedAt);
