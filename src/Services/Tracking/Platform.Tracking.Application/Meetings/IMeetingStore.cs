using Platform.Tracking.Domain.Meetings;

namespace Platform.Tracking.Application.Meetings;

public interface IMeetingStore
{
    Task LockAsync(Guid tripId, CancellationToken cancellationToken);

    Task<Meeting?> FindAsync(Guid tripId, CancellationToken cancellationToken);

    void Add(Meeting meeting);

    Task ForgetAccountAsync(Guid accountId, CancellationToken cancellationToken);
}

public interface ITrackBook
{
    Task<bool> KeepAsync(Guid tripId, Guid accountId, LiveTrack track, TimeSpan keptFor, CancellationToken cancellationToken);

    Task<FoundTrack> FindAsync(Guid tripId, Guid accountId, CancellationToken cancellationToken);

    Task<bool> ForgetAsync(Guid tripId, Guid accountId, CancellationToken cancellationToken);
}

public sealed record FoundTrack(bool IsAnswered, LiveTrack? Track);
