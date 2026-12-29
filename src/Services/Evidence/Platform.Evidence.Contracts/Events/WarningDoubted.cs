namespace Platform.Evidence.Contracts.Events;

public sealed record WarningDoubted(Guid HoleId, Guid DoubtId, DateTimeOffset WarnedAt);
