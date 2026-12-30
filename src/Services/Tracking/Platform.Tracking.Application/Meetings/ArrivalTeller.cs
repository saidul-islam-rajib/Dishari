using Platform.Application;
using Platform.Domain;
using Platform.Tracking.Contracts.Events;
using Platform.Tracking.Domain.Meetings;

namespace Platform.Tracking.Application.Meetings;

public sealed record ToldArrival(ArrivalGoal Goal, DateTimeOffset ArrivesAt)
{
    public bool IsNear(ToldArrival other, TimeSpan step)
    {
        ArgumentNullException.ThrowIfNull(other);
        return Goal == other.Goal && (ArrivesAt - other.ArrivesAt).Duration() < step;
    }
}

public sealed class ArrivalTeller(IMeetingNotes notes, ISettings settings, IUnitOfWork unitOfWork, IEventPublisher publisher)
{
    public async Task TellAsync(Meeting meeting, ToldArrival? before, ArrivalGoal goal, TimeSpan? left, DateTimeOffset at, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(meeting);
        var values = await settings.ReadAsync(cancellationToken);

        if (left is not { } time)
        {
            return;
        }

        var arrival = new ToldArrival(goal, at + time);

        if (before?.IsNear(arrival, values.Seconds(TrackingSettings.ArrivalStepSeconds)) == true)
        {
            return;
        }

        await unitOfWork.ExecuteAsync(
            async _ =>
            {
                await publisher.PublishAsync(
                    new ArrivalChanged(meeting.Id.Value, meeting.CustomerId, meeting.RiderId!.Value, goal, arrival.ArrivesAt, at),
                    meeting.Id.Value.ToString());
                return Result.Success(Unit.Value);
            },
            keepChangesOnFailure: false,
            cancellationToken);
        await notes.KeepAsync(meeting.Id.Value, arrival, values.Seconds(TrackingSettings.LastKnownSeconds), cancellationToken);
    }
}
