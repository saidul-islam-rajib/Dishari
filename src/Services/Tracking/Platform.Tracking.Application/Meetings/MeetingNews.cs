using Platform.Tracking.Application.Paths;
using Platform.Tracking.Application.Shares;
using Platform.Tracking.Domain.Meetings;

namespace Platform.Tracking.Application.Meetings;

public sealed class MeetingNews(IMeetingStore meetings, ITrackBook tracks, IMeetingNotes notes, PathSaver paths, IShareStore shares)
{
    public Task LearnAcceptedAsync(Guid tripId, Guid customerId, Guid riderId, DateTimeOffset at, CancellationToken cancellationToken) =>
        LearnAsync(tripId, customerId, meeting => meeting.Accept(riderId, at), cancellationToken);

    public Task LearnRiderLeftAsync(Guid tripId, Guid customerId, Guid riderId, DateTimeOffset at, CancellationToken cancellationToken) =>
        LearnAsync(tripId, customerId, meeting => meeting.LoseRider(riderId, at), cancellationToken);

    public Task LearnStartedAsync(Guid tripId, Guid customerId, Guid riderId, DateTimeOffset at, CancellationToken cancellationToken) =>
        LearnAsync(tripId, customerId, meeting => meeting.Start(riderId, at), cancellationToken);

    public Task LearnEndedAsync(Guid tripId, Guid customerId, DateTimeOffset at, CancellationToken cancellationToken) =>
        LearnAsync(tripId, customerId, meeting => meeting.End(at), cancellationToken);

    public async Task LearnRouteChangedAsync(Guid tripId, CancellationToken cancellationToken)
    {
        await meetings.LockAsync(tripId, cancellationToken);
        await notes.ForgetAsync(tripId, cancellationToken);
    }

    private async Task LearnAsync(Guid tripId, Guid customerId, Func<Meeting, bool> learn, CancellationToken cancellationToken)
    {
        await meetings.LockAsync(tripId, cancellationToken);
        var meeting = await meetings.FindAsync(tripId, cancellationToken);

        if (meeting is null)
        {
            meeting = new Meeting(new MeetingId(tripId), customerId);
            meetings.Add(meeting);
        }

        var riderBefore = meeting.RiderId;

        if (!learn(meeting))
        {
            return;
        }

        await notes.ForgetAsync(tripId, cancellationToken);

        if (meeting.State == MeetingState.Ended)
        {
            await paths.SaveAsync(meeting, cancellationToken);
            await shares.ForgetTripAsync(tripId, cancellationToken);
        }

        if (!meeting.Shows(MeetingSide.Customer))
        {
            await tracks.ForgetAsync(tripId, customerId, cancellationToken);
        }

        if (riderBefore is { } rider && (rider != meeting.RiderId || !meeting.Shows(MeetingSide.Rider)))
        {
            await tracks.ForgetAsync(tripId, rider, cancellationToken);
        }
    }
}
