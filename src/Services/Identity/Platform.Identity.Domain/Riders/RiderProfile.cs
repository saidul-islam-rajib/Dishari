using Platform.Domain;

namespace Platform.Identity.Domain.Riders;

public readonly record struct RiderProfileId(Guid Value) : IEntityId<RiderProfileId>
{
    public static RiderProfileId From(Guid value) => new(value);
}

public static class RiderErrorCodes
{
    public const string Unknown = "riders.unknown";
    public const string NotFound = "riders.not_found";
    public const string NumberNeeded = "riders.number_needed";
    public const string UnknownCity = "riders.unknown_city";
    public const string BeingChecked = "riders.being_checked";
    public const string NotReady = "riders.not_ready";
    public const string PapersOpen = "riders.papers_open";
    public const string WrongState = "riders.wrong_state";
    public const string UnknownVehicle = "riders.unknown_vehicle";
    public const string TooManyVehicles = "riders.too_many_vehicles";
    public const string VehicleFixed = "riders.vehicle_fixed";
    public const string VehicleInUse = "riders.vehicle_in_use";
}

public enum RiderState
{
    Open,
    Waiting,
    Refused,
    Approved,
    Stopped,
}

public sealed class RiderProfile : AggregateRoot<RiderProfileId>
{
    public RiderProfile(RiderProfileId id, string city, string? invitedBy, DateTimeOffset now)
        : base(id)
    {
        OpenedAt = now;
        City = city;
        InvitedBy = invitedBy;
    }

    private RiderProfile()
    {
    }

    public Guid AccountId => Id.Value;

    public string City { get; private set; } = string.Empty;

    public string? InvitedBy { get; private set; }

    public RiderState State { get; private set; }

    public string? Reason { get; private set; }

    public VehicleId? VehicleInUse { get; private set; }

    public DateTimeOffset OpenedAt { get; private set; }

    public DateTimeOffset? LessonPassedAt { get; private set; }

    public DateTimeOffset? SentAt { get; private set; }

    public DateTimeOffset? DecidedAt { get; private set; }

    public Guid? DecidedBy { get; private set; }

    public RiderStanding Standing { get; private set; } = RiderStanding.None;

    public DateTimeOffset? StandingAt { get; private set; }

    public int Version { get; private set; }

    public bool IsBeingChecked => State == RiderState.Waiting;

    public bool WasApproved => State is RiderState.Approved or RiderState.Stopped;

    public Result Change(string city, string? invitedBy)
    {
        if (IsBeingChecked)
        {
            return new Error(RiderErrorCodes.BeingChecked, ErrorKind.Conflict);
        }

        City = city;
        InvitedBy = invitedBy;
        return Result.Success();
    }

    public void PassLesson(DateTimeOffset now) => LessonPassedAt ??= now;

    public void Use(VehicleId vehicle) => VehicleInUse = vehicle;

    public Result Send(bool areAllGiven, DateTimeOffset now)
    {
        if (State is not (RiderState.Open or RiderState.Refused))
        {
            return new Error(RiderErrorCodes.WrongState, ErrorKind.Conflict);
        }

        if (!areAllGiven || LessonPassedAt is null)
        {
            return new Error(RiderErrorCodes.NotReady, ErrorKind.Conflict);
        }

        State = RiderState.Waiting;
        Reason = null;
        SentAt = now;
        return Result.Success();
    }

    public Result Approve(bool areAllGood, Guid by, DateTimeOffset now) => areAllGood && LessonPassedAt is not null
        ? Decide(RiderState.Waiting, RiderState.Approved, null, by, now)
        : new Error(RiderErrorCodes.PapersOpen, ErrorKind.Conflict);

    public Result Refuse(string reason, Guid by, DateTimeOffset now) =>
        Decide(RiderState.Waiting, RiderState.Refused, reason, by, now);

    public Result Stop(string reason, Guid by, DateTimeOffset now) =>
        Decide(RiderState.Approved, RiderState.Stopped, reason, by, now);

    public Result Resume(Guid by, DateTimeOffset now) =>
        Decide(RiderState.Stopped, RiderState.Approved, null, by, now);

    public bool Stand(RiderStanding standing, DateTimeOffset now)
    {
        StandingAt = now;

        if (Standing == standing)
        {
            return false;
        }

        Standing = standing;
        Version++;
        return true;
    }

    private Result Decide(RiderState from, RiderState to, string? reason, Guid by, DateTimeOffset now)
    {
        if (State != from)
        {
            return new Error(RiderErrorCodes.WrongState, ErrorKind.Conflict);
        }

        State = to;
        Reason = reason;
        DecidedBy = by;
        DecidedAt = now;
        return Result.Success();
    }
}
