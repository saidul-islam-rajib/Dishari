namespace Platform.Identity.Contracts.Events;

public sealed record ServiceLicenceChanged(string Service, bool IsOpen, DateOnly? GoodUntil, int Version);
