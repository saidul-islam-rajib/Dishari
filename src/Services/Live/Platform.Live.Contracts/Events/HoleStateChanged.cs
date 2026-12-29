namespace Platform.Live.Contracts.Events;

public sealed record HoleStateChanged(Guid HoleId, int Version, bool Active, Guid? MergedInto);
