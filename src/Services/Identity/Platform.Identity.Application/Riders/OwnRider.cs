using Platform.Application;
using Platform.Domain;
using Platform.Identity.Domain.Riders;

namespace Platform.Identity.Application.Riders;

public sealed record OwnVehicle(
    Guid Id, string Kind, string Brand, string Model, string Color, int Year, string Plate, bool IsOwn, bool IsInUse);

public sealed record OwnRider(
    string City, string Name, string? InvitedBy, RiderState State, IReadOnlyList<OwnVehicle> Vehicles);

public sealed record OwnRiderAnswer(OwnRider? Rider);

public sealed class OwnRiderRoom(IRiderStore riders, IPersonalData personalData, ICurrentUser user)
{
    public Guid AccountId => user.AccountId!.Value;

    public async Task<Result<RiderProfile>> FindAsync(CancellationToken cancellationToken)
    {
        await riders.LockAsync(AccountId, cancellationToken);
        return await riders.FindAsync(AccountId, cancellationToken) is { } profile
            ? profile
            : new Error(RiderErrorCodes.Unknown, ErrorKind.NotFound);
    }

    public async Task<OwnRider> ShowAsync(RiderProfile profile, CancellationToken cancellationToken) =>
        Show(profile, await riders.ListVehiclesAsync(AccountId, cancellationToken));

    public OwnRider Show(RiderProfile profile, IEnumerable<Vehicle> vehicles)
    {
        ArgumentNullException.ThrowIfNull(profile);
        return new OwnRider(
            profile.City,
            personalData.Reveal(profile.NameContent),
            profile.InvitedBy,
            profile.State,
            [.. vehicles.OrderBy(vehicle => vehicle.AddedAt).ThenBy(vehicle => vehicle.Id.Value).Select(vehicle => new OwnVehicle(
                vehicle.Id.Value,
                vehicle.Kind,
                vehicle.Brand,
                vehicle.Model,
                vehicle.Color,
                vehicle.Year,
                personalData.Reveal(vehicle.PlateContent),
                vehicle.IsOwn,
                vehicle.Id == profile.VehicleInUse))]);
    }
}

public sealed record ReadOwnRider : IQuery<OwnRiderAnswer>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class ReadOwnRiderHandler(IRiderStore riders, OwnRiderRoom room) : IRequestHandler<ReadOwnRider, OwnRiderAnswer>
{
    public async Task<Result<OwnRiderAnswer>> HandleAsync(ReadOwnRider request, CancellationToken cancellationToken) =>
        new OwnRiderAnswer(await riders.FindAsync(room.AccountId, cancellationToken) is { } profile
            ? await room.ShowAsync(profile, cancellationToken)
            : null);
}
