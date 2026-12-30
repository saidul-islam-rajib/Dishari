using Platform.Application;
using Platform.Domain;
using Platform.Tracking.Contracts.Events;
using Platform.Tracking.Domain.Meetings;

namespace Platform.Tracking.Application.Meetings;

public sealed class MeetingFollower(
    IMeetingNotes notes, ITrackBook tracks, IRoads roads, ISettings settings, IUnitOfWork unitOfWork, IEventPublisher publisher, ArrivalTeller arrivals)
{
    public static WanderRule ReadWander(SettingValues values)
    {
        ArgumentNullException.ThrowIfNull(values);
        return new WanderRule(
            values.WholeNumber(TrackingSettings.AwayMetres),
            values.WholeNumber(TrackingSettings.FarMetres),
            values.WholeNumber(TrackingSettings.GoodAccuracy),
            values.WholeNumber(TrackingSettings.AwayTimes));
    }

    public async Task FollowCustomerAsync(Guid tripId, LivePoint customer, CancellationToken cancellationToken)
    {
        var values = await settings.ReadAsync(cancellationToken);

        if (await notes.ReadAsync(tripId, cancellationToken) is { Plan: { } plan } note
            && Wandering.Follow(note.Wandering, plan.Pickup, customer, ReadWander(values)) is { } wandering
            && wandering != note.Wandering)
        {
            await notes.KeepAsync(tripId, wandering, values.Seconds(TrackingSettings.LastKnownSeconds), cancellationToken);
        }
    }

    public async Task FollowRiderAsync(Meeting meeting, LivePoint rider, bool wantsPickup, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(meeting);
        ArgumentNullException.ThrowIfNull(rider);
        var tripId = meeting.Id.Value;

        if (await notes.ReadAsync(tripId, cancellationToken) is not { } note)
        {
            return;
        }

        var values = await settings.ReadAsync(cancellationToken);
        var customer = (await tracks.FindAsync(tripId, meeting.CustomerId, cancellationToken)).Track?.Newest;

        if (await PlanAsync(meeting, note, rider, customer, wantsPickup, values, cancellationToken) is not { } plan)
        {
            return;
        }

        var approach = Approach.Follow(note.Approach, plan, rider, customer?.Place, ReadApproach(values));

        if (approach.Step != note.Approach?.Step)
        {
            await unitOfWork.ExecuteAsync(
                async _ =>
                {
                    await publisher.PublishAsync(
                        new RiderApproachChanged(tripId, meeting.RiderId!.Value, Write(approach.Step), approach.Since), tripId.ToString());
                    return Result.Success(Unit.Value);
                },
                keepChangesOnFailure: false,
                cancellationToken);
        }

        await notes.KeepAsync(tripId, approach, values.Seconds(TrackingSettings.LastKnownSeconds), cancellationToken);
        await arrivals.TellAsync(meeting, note.Arrival, ArrivalGoal.Pickup, approach.TimeLeft, rider.At, cancellationToken);
    }

    private async Task<RoadPlan?> PlanAsync(
        Meeting meeting, MeetingNote note, LivePoint rider, LivePoint? customer, bool wantsPickup, SettingValues values, CancellationToken cancellationToken)
    {
        var plan = note.Plan;
        var target = plan is null ? null : note.Wandering?.ChooseTarget(plan, customer, wantsPickup, ReadWander(values)) ?? plan.Pickup;

        if (plan is not null && target == plan.Target && !plan.IsLeft(rider.Place, values.WholeNumber(TrackingSettings.OffRoadMetres)))
        {
            return plan;
        }

        if (!await notes.MayAskAsync(meeting.Id.Value, values.Seconds(TrackingSettings.RoadAgainSeconds), cancellationToken))
        {
            return plan;
        }

        var toCustomer = plan is not null && target != plan.Pickup;

        if (await roads.AskAsync(meeting.Id.Value, meeting.RiderId!.Value, rider.Place, toCustomer ? target : null, cancellationToken) is not { } found)
        {
            return plan;
        }

        var next = new RoadPlan(
            Guid.CreateVersion7(), found.Pickup, toCustomer ? target! : found.Pickup, toCustomer, found.Line, found.Metres, found.Seconds);
        await notes.KeepAsync(meeting.Id.Value, next, values.Seconds(TrackingSettings.LastKnownSeconds), cancellationToken);
        return next;
    }

    private static ApproachRule ReadApproach(SettingValues values) => new(
        values.WholeNumber(TrackingSettings.ArriveMetres),
        values.WholeNumber(TrackingSettings.StillMetres),
        values.Seconds(TrackingSettings.StandingSeconds),
        values.WholeNumber(TrackingSettings.WrongWayMetres));

    private static RiderApproach Write(ApproachStep step) => step switch
    {
        ApproachStep.Standing => RiderApproach.Standing,
        ApproachStep.WrongWay => RiderApproach.WrongWay,
        ApproachStep.AtPickup => RiderApproach.AtPickup,
        _ => RiderApproach.Coming,
    };
}
