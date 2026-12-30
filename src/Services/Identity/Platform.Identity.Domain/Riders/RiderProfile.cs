using Platform.Domain;

namespace Platform.Identity.Domain.Riders;

public readonly record struct RiderProfileId(Guid Value) : IEntityId<RiderProfileId>
{
    public static RiderProfileId From(Guid value) => new(value);
}

public static class RiderErrorCodes
{
    public const string Unknown = "riders.unknown";
    public const string NumberNeeded = "riders.number_needed";
    public const string UnknownCity = "riders.unknown_city";
    public const string BeingChecked = "riders.being_checked";
    public const string NameFixed = "riders.name_fixed";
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

public sealed record RiderDetails(string City, byte[] NameContent, string? InvitedBy);

public sealed class RiderProfile : AggregateRoot<RiderProfileId>
{
    public RiderProfile(RiderProfileId id, RiderDetails details, DateTimeOffset now)
        : base(id)
    {
        OpenedAt = now;
        Take(details);
    }

    private RiderProfile()
    {
    }

    public Guid AccountId => Id.Value;

    public string City { get; private set; } = string.Empty;

    public byte[] NameContent { get; private set; } = [];

    public string? InvitedBy { get; private set; }

    public RiderState State { get; private set; }

    public VehicleId? VehicleInUse { get; private set; }

    public DateTimeOffset OpenedAt { get; private set; }

    public DateTimeOffset? LessonPassedAt { get; private set; }

    public bool IsBeingChecked => State == RiderState.Waiting;

    public bool WasApproved => State is RiderState.Approved or RiderState.Stopped;

    public Result Change(RiderDetails details, bool isSameName)
    {
        ArgumentNullException.ThrowIfNull(details);

        if (IsBeingChecked)
        {
            return new Error(RiderErrorCodes.BeingChecked, ErrorKind.Conflict);
        }

        if (WasApproved && !isSameName)
        {
            return new Error(RiderErrorCodes.NameFixed, ErrorKind.Conflict, "name");
        }

        Take(details);
        return Result.Success();
    }

    public void PassLesson(DateTimeOffset now) => LessonPassedAt ??= now;

    public void Use(VehicleId vehicle) => VehicleInUse = vehicle;

    private void Take(RiderDetails details)
    {
        ArgumentNullException.ThrowIfNull(details);
        City = details.City;
        NameContent = details.NameContent;
        InvitedBy = details.InvitedBy;
    }
}
