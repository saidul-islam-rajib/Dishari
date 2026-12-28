using Platform.Domain;

namespace Platform.Accounts.Domain.Settings;

public sealed record SettingChanged(Guid EventId, DateTimeOffset OccurredAt, Setting Setting)
    : DomainEvent(EventId, OccurredAt);
