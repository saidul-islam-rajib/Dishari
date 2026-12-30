using FluentValidation;
using Platform.Application;
using Platform.Dangers;
using Platform.Domain;
using Platform.Tracking.Application.Paths;
using Platform.Tracking.Application.Places;
using Platform.Tracking.Domain.Meetings;

namespace Platform.Tracking.Application.Meetings;

public static class MeetingErrorCodes
{
    public const string Unknown = "meetings.unknown";
    public const string NoRoad = "meetings.no_road";
    public const string PlaceNotNeeded = "meetings.place_not_needed";
}

public sealed record SeenPlace(Place Place, double AccuracyMetres, bool IsStanding, DateTimeOffset At, bool IsFresh);

public enum MeetingStep
{
    Coming,
    AlmostThere,
    Arrived,
    Standing,
    WrongWay,
}

public sealed record MeetingView(
    MeetingStep Step, int Metres, bool IsAbout, DateTimeOffset? ArrivesAt, DateTimeOffset At, bool IsFresh, bool LeadsToCustomer, Guid RoadNumber)
{
    private const int MetresInKilometre = 1000;
    private const int NearStep = 10;
    private const int FarStep = 100;

    public static MeetingView From(Approach approach, RoadPlan plan, int nearMetres, bool isFresh)
    {
        ArgumentNullException.ThrowIfNull(approach);
        ArgumentNullException.ThrowIfNull(plan);
        var step = approach.Step switch
        {
            ApproachStep.AtPickup => MeetingStep.Arrived,
            ApproachStep.Standing => MeetingStep.Standing,
            ApproachStep.WrongWay => MeetingStep.WrongWay,
            _ when approach.Metres <= nearMetres => MeetingStep.AlmostThere,
            _ => MeetingStep.Coming,
        };
        var metres = Round(approach.Metres, NearStep);
        return new MeetingView(
            step,
            metres < MetresInKilometre ? metres : Round(approach.Metres, FarStep),
            approach.IsAbout,
            approach.At + approach.TimeLeft,
            approach.At,
            isFresh,
            plan.LeadsToCustomer,
            plan.Number);
    }

    private static int Round(double metres, int step) => (int)Math.Round(metres / step, MidpointRounding.AwayFromZero) * step;
}

public sealed record LiveTrip(MeetingState State, MeetingSide You, SeenPlace? Other)
{
    public MeetingView? Meeting { get; init; }

    public bool NeedsNewPickup { get; init; }
}

public sealed record TripRoadView(Guid Number, bool LeadsToCustomer, IReadOnlyList<Place> Line);

public sealed class LiveTripReader(IMeetingStore meetings, ITrackBook tracks, IMeetingNotes notes, ISettings settings, ICurrentUser user, TimeProvider clock)
{
    public async Task<(Meeting Meeting, MeetingSide Side)?> FindAsync(Guid tripId, CancellationToken cancellationToken) =>
        await meetings.FindAsync(tripId, cancellationToken) is { } meeting && meeting.SideOf(user.AccountId!.Value) is { } side
            ? (meeting, side)
            : null;

    public async Task<Result<LiveTrip>> ReadAsync(Meeting meeting, MeetingSide side, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(meeting);
        var note = meeting.State == MeetingState.Coming ? await notes.ReadAsync(meeting.Id.Value, cancellationToken) : null;
        var otherSide = side == MeetingSide.Customer ? MeetingSide.Rider : MeetingSide.Customer;
        var other = otherSide == MeetingSide.Customer ? meeting.CustomerId : meeting.RiderId;

        if (other is not { } account || !meeting.Shows(otherSide))
        {
            return new LiveTrip(meeting.State, side, null);
        }

        var values = await settings.ReadAsync(cancellationToken);
        var fresh = values.Seconds(TrackingSettings.FreshSeconds);
        var now = clock.GetUtcNow();
        var view = new LiveTrip(meeting.State, side, null)
        {
            Meeting = note is { Plan: { } plan, Approach: { } approach }
                ? MeetingView.From(approach, plan, values.WholeNumber(TrackingSettings.NearMetres), now - approach.At <= fresh)
                : null,
            NeedsNewPickup = side == MeetingSide.Customer && note?.Wandering?.IsFar(MeetingFollower.ReadWander(values)) == true,
        };

        if (otherSide == MeetingSide.Customer && note?.Wandering?.IsAway != true)
        {
            return view;
        }

        var found = await tracks.FindAsync(meeting.Id.Value, account, cancellationToken);

        if (!found.IsAnswered)
        {
            return new Error(PlaceErrorCodes.NotKept, ErrorKind.Unavailable);
        }

        return view with
        {
            Other = found.Track?.Newest is { } point
                ? new SeenPlace(point.Place, point.AccuracyMetres, point.IsStanding, point.At, now - point.At <= fresh)
                : null,
        };
    }
}

public sealed record ReadLiveTrip(Guid Id) : IQuery<LiveTrip>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class ReadLiveTripHandler(LiveTripReader reader) : IRequestHandler<ReadLiveTrip, LiveTrip>
{
    public async Task<Result<LiveTrip>> HandleAsync(ReadLiveTrip request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return await reader.FindAsync(request.Id, cancellationToken) is var (meeting, side)
            ? await reader.ReadAsync(meeting, side, cancellationToken)
            : new Error(MeetingErrorCodes.Unknown, ErrorKind.NotFound);
    }
}

public sealed record SendTripPlace(Guid TripId, Place Place, double AccuracyMetres, bool IsStanding, DateTimeOffset At, bool WantsPickup = false)
    : IQuery<LiveTrip>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class SendTripPlaceValidator : AbstractValidator<SendTripPlace>
{
    public SendTripPlaceValidator()
    {
        RuleFor(request => request.Place).Must(place => place?.IsReal == true).WithErrorCode(RequestErrorCodes.OutOfRange);
        RuleFor(request => request.AccuracyMetres).Must(metres => metres >= 0 && double.IsFinite(metres)).WithErrorCode(RequestErrorCodes.OutOfRange);
    }
}

public sealed class SendTripPlaceHandler(
    LiveTripReader reader, MeetingFollower follower, RideWatcher watcher, PathKeeper paths, ITrackBook tracks, IPlaceBook places, ISettings settings, ICurrentUser user, TimeProvider clock)
    : IRequestHandler<SendTripPlace, LiveTrip>
{
    public async Task<Result<LiveTrip>> HandleAsync(SendTripPlace request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (await reader.FindAsync(request.TripId, cancellationToken) is not var (meeting, side))
        {
            return new Error(MeetingErrorCodes.Unknown, ErrorKind.NotFound);
        }

        if (!meeting.Shows(side))
        {
            return new Error(MeetingErrorCodes.PlaceNotNeeded, ErrorKind.Conflict);
        }

        var account = user.AccountId!.Value;
        var found = await tracks.FindAsync(request.TripId, account, cancellationToken);

        if (!found.IsAnswered)
        {
            return new Error(PlaceErrorCodes.NotKept, ErrorKind.Unavailable);
        }

        var values = await settings.ReadAsync(cancellationToken);
        var now = clock.GetUtcNow();
        var point = new LivePoint(
            Place.Create(request.Place.Latitude, request.Place.Longitude), request.AccuracyMetres, request.IsStanding, request.At < now ? request.At : now);
        var track = LiveTrack.Add(
            found.Track,
            point,
            new JumpRule(values.WholeNumber(TrackingSettings.HighestKmh), values.WholeNumber(TrackingSettings.WorstAccuracy)));

        if (track != found.Track && !await tracks.KeepAsync(
                request.TripId, account, track, values.Seconds(TrackingSettings.LastKnownSeconds), cancellationToken))
        {
            return new Error(PlaceErrorCodes.NotKept, ErrorKind.Unavailable);
        }

        if (side == MeetingSide.Rider && track.Newest == point)
        {
            await places.KeepAsync(
                new PhonePlace(account, point.Place, point.IsStanding), values.Seconds(TrackingSettings.FreshSeconds), cancellationToken);
        }

        if (meeting.State == MeetingState.Riding && track.Newest == point)
        {
            await paths.AddAsync(meeting, point, cancellationToken);
            await watcher.FollowAsync(meeting, point, cancellationToken);
        }

        if (meeting.State == MeetingState.Coming && track.Newest == point)
        {
            await (side == MeetingSide.Rider
                ? follower.FollowRiderAsync(meeting, point, request.WantsPickup, cancellationToken)
                : follower.FollowCustomerAsync(request.TripId, point, cancellationToken));
        }

        return await reader.ReadAsync(meeting, side, cancellationToken);
    }
}

public sealed record ReadTripRoad(Guid Id) : IQuery<TripRoadView>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class ReadTripRoadHandler(LiveTripReader reader, IMeetingNotes notes) : IRequestHandler<ReadTripRoad, TripRoadView>
{
    public async Task<Result<TripRoadView>> HandleAsync(ReadTripRoad request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return await reader.FindAsync(request.Id, cancellationToken) is { Meeting.State: MeetingState.Coming }
            && (await notes.ReadAsync(request.Id, cancellationToken))?.Plan is { } plan
                ? new TripRoadView(plan.Number, plan.LeadsToCustomer, plan.Line)
                : new Error(MeetingErrorCodes.NoRoad, ErrorKind.NotFound);
    }
}

public sealed record StopTripPlace(Guid TripId) : IQuery<Unit>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class StopTripPlaceHandler(LiveTripReader reader, ITrackBook tracks, ICurrentUser user) : IRequestHandler<StopTripPlace, Unit>
{
    public async Task<Result<Unit>> HandleAsync(StopTripPlace request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (await reader.FindAsync(request.TripId, cancellationToken) is null)
        {
            return new Error(MeetingErrorCodes.Unknown, ErrorKind.NotFound);
        }

        return await tracks.ForgetAsync(request.TripId, user.AccountId!.Value, cancellationToken)
            ? Unit.Value
            : new Error(PlaceErrorCodes.NotKept, ErrorKind.Unavailable);
    }
}
