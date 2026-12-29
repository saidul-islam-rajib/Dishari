namespace Platform.Evidence.Domain.Viewing;

public sealed class StaffViewer(Guid accountId)
{
    public Guid AccountId { get; private set; } = accountId;

    public DateTimeOffset? StoppedAt { get; private set; }

    public DateTimeOffset? ResumedAt { get; private set; }

    public void Stop(DateTimeOffset now) => StoppedAt = now;

    public void Resume(DateTimeOffset now)
    {
        StoppedAt = null;
        ResumedAt = now;
    }

    public DateTimeOffset CountFrom(DateTimeOffset after) => ResumedAt > after ? ResumedAt.Value : after;

    public TimeSpan? FindWait(DateTimeOffset now, TimeSpan length) =>
        StoppedAt + length - now is { } left && left > TimeSpan.Zero ? left : null;
}
