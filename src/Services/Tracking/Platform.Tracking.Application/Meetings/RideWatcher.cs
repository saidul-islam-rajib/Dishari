using Platform.Application;
using Platform.Dangers;
using Platform.Domain;
using Platform.Tracking.Application.Places;
using Platform.Tracking.Contracts.Events;
using Platform.Tracking.Domain.Meetings;

namespace Platform.Tracking.Application.Meetings;

public sealed class RideWatcher(
    IMeetingNotes notes,
    IRoads roads,
    IPlaceBook places,
    ISettings settings,
    IUnitOfWork unitOfWork,
    IEventPublisher publisher,
    IIdentifierSource identifiers,
    ArrivalTeller arrivals)
{
    public async Task FollowAsync(Meeting meeting, LivePoint point, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(meeting);
        ArgumentNullException.ThrowIfNull(point);
        var values = await settings.ReadAsync(cancellationToken);

        if (await notes.ReadAsync(meeting.Id.Value, cancellationToken) is not { } note
            || (note.Plan ?? await PlanAsync(meeting, values, cancellationToken)) is not { } plan)
        {
            return;
        }

        var rule = ReadRule(values);
        var watch = RideWatch.Follow(note.Watch, plan, point, rule);

        if (watch.ShouldTell(rule) && !(watch.Doubt == RideDoubt.LongStop && await IsJamAsync(meeting, point.Place, values, cancellationToken)))
        {
            await TellAsync(meeting, watch, cancellationToken);
            watch = watch.Told();
        }

        await notes.KeepAsync(meeting.Id.Value, plan, KeptFor(values), cancellationToken);
        await notes.KeepAsync(meeting.Id.Value, watch, KeptFor(values), cancellationToken);
        await arrivals.TellAsync(meeting, note.Arrival, ArrivalGoal.Destination, plan.TimeLeft(point.Place), point.At, cancellationToken);
    }

    private static TimeSpan KeptFor(SettingValues values) =>
        values.Seconds(TrackingSettings.LastKnownSeconds) + TimeSpan.FromMinutes(values.WholeNumber(TrackingSettings.WatchAgainMinutes));

    private static WatchRule ReadRule(SettingValues values) => new(
        values.WholeNumber(TrackingSettings.WatchStillMetres),
        TimeSpan.FromMinutes(values.WholeNumber(TrackingSettings.WatchStopMinutes)),
        values.WholeNumber(TrackingSettings.WatchStopReach),
        values.WholeNumber(TrackingSettings.WatchOffRoadMetres),
        TimeSpan.FromMinutes(values.WholeNumber(TrackingSettings.WatchOffRoadMinutes)),
        values.Seconds(TrackingSettings.WatchGapSeconds),
        TimeSpan.FromMinutes(values.WholeNumber(TrackingSettings.WatchAgainMinutes)));

    private async Task<RoadPlan?> PlanAsync(Meeting meeting, SettingValues values, CancellationToken cancellationToken)
    {
        if (!await notes.MayAskAsync(meeting.Id.Value, values.Seconds(TrackingSettings.RoadAgainSeconds), cancellationToken)
            || await roads.AskRideAsync(meeting.Id.Value, meeting.RiderId!.Value, cancellationToken) is not { } ride)
        {
            return null;
        }

        return new RoadPlan(Guid.CreateVersion7(), ride.Stops[0], ride.Stops[^1], false, ride.Line, ride.Metres, ride.Seconds) { Stops = ride.Stops };
    }

    private async Task<bool> IsJamAsync(Meeting meeting, Place place, SettingValues values, CancellationToken cancellationToken)
    {
        var needed = values.WholeNumber(TrackingSettings.WatchJamPhones);
        var others = await places.FindAsync(
            place, values.WholeNumber(TrackingSettings.WatchJamMetres), values.WholeNumber(TrackingSettings.MostNearby), cancellationToken);
        return others?.Count(other => other.IsStanding && other.AccountId != meeting.RiderId && other.AccountId != meeting.CustomerId) >= needed;
    }

    private Task<Result<Unit>> TellAsync(Meeting meeting, RideWatch watch, CancellationToken cancellationToken) => unitOfWork.ExecuteAsync(
        async _ =>
        {
            await publisher.PublishAsync(
                new TripLooksUnusual(
                    identifiers.Next(),
                    meeting.Id.Value,
                    meeting.CustomerId,
                    meeting.RiderId!.Value,
                    watch.Doubt == RideDoubt.LongStop ? TripDoubt.LongStop : TripDoubt.OtherRoad,
                    watch.Newest.Place.Latitude,
                    watch.Newest.Place.Longitude,
                    watch.Newest.AccuracyMetres,
                    watch.Newest.At),
                meeting.Id.Value.ToString());
            return Result.Success(Unit.Value);
        },
        keepChangesOnFailure: false,
        cancellationToken);
}
