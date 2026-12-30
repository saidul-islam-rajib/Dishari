namespace Platform.Identity.Contracts.Events;

public sealed record PersonChecked(Guid AccountId, bool IsChecked, bool? IsWoman, int Version);
