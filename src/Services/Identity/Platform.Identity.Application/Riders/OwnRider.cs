using Platform.Application;
using Platform.Domain;
using Platform.Identity.Application.Papers;
using Platform.Identity.Application.People;
using Platform.Identity.Application.Rules;
using Platform.Identity.Domain.Papers;
using Platform.Identity.Domain.Riders;

namespace Platform.Identity.Application.Riders;

public sealed record OwnVehicle(
    Guid Id, string Kind, string Brand, string Model, string Color, int Year, string Plate, bool IsOwn, bool IsInUse)
{
    public static OwnVehicle Of(Vehicle vehicle, RiderProfile rider, IPersonalData personalData)
    {
        ArgumentNullException.ThrowIfNull(vehicle);
        ArgumentNullException.ThrowIfNull(rider);
        ArgumentNullException.ThrowIfNull(personalData);
        return new OwnVehicle(
            vehicle.Id.Value,
            vehicle.Kind,
            vehicle.Brand,
            vehicle.Model,
            vehicle.Color,
            vehicle.Year,
            personalData.Reveal(vehicle.PlateContent),
            vehicle.IsOwn,
            vehicle.Id == rider.VehicleInUse);
    }
}

public sealed record OwnPaper(
    Guid Id, string Kind, Guid? VehicleId, PaperState State, DateOnly? LastDay, DateTimeOffset GivenAt, PaperRefusal? Refusal)
{
    public static OwnPaper Of(Paper paper)
    {
        ArgumentNullException.ThrowIfNull(paper);
        return new OwnPaper(
            paper.Id.Value, paper.Kind, paper.VehicleId?.Value, paper.State, paper.LastDay, paper.GivenAt, paper.Refusal);
    }
}

public sealed record OwnRider(
    string City,
    string Name,
    string? InvitedBy,
    RiderState State,
    string? Reason,
    bool HasPassedLesson,
    IReadOnlyList<OwnVehicle> Vehicles,
    IReadOnlyList<OwnPaper> Papers,
    IReadOnlyList<PaperStep> Steps,
    DateOnly? GoodUntil);

public sealed record OwnRiderAnswer(OwnRider? Rider);

public sealed class ReadinessReader(VehicleNeedsReader needs, IPaperCatalog catalog, LocalCalendar calendar, TimeProvider clock)
{
    public async Task<Readiness?> ReadAsync(
        RiderProfile profile, IEnumerable<Vehicle> vehicles, IReadOnlyCollection<Paper> papers, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(profile);
        return vehicles.SingleOrDefault(vehicle => vehicle.Id == profile.VehicleInUse) is { } vehicle
            && await needs.FindAsync(vehicle.Kind, cancellationToken) is { } needed
                ? Readiness.Of(needed, vehicle, papers, catalog.Find, clock.GetDate(calendar.Zone))
                : null;
    }
}

public sealed class OwnRiderRoom(
    IRiderStore riders,
    IPaperStore papers,
    IPersonStore people,
    ReadinessReader readiness,
    IPersonalData personalData,
    ICurrentUser user)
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
        await ShowAsync(profile, await riders.ListVehiclesAsync(AccountId, cancellationToken), cancellationToken);

    public async Task<OwnRider> ShowAsync(
        RiderProfile profile, IReadOnlyCollection<Vehicle> vehicles, CancellationToken cancellationToken) =>
        await ShowAsync(profile, vehicles, await papers.ListAsync(AccountId, cancellationToken), cancellationToken);

    public async Task<OwnRider> ShowAsync(
        RiderProfile profile,
        IReadOnlyCollection<Vehicle> vehicles,
        IReadOnlyCollection<Paper> own,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var ready = await readiness.ReadAsync(profile, vehicles, own, cancellationToken);
        return new OwnRider(
            profile.City,
            personalData.Reveal((await people.FindAsync(profile.AccountId, cancellationToken))!.NameContent),
            profile.InvitedBy,
            profile.State,
            profile.Reason,
            profile.LessonPassedAt is not null,
            [.. vehicles.OrderBy(vehicle => vehicle.AddedAt).ThenBy(vehicle => vehicle.Id.Value)
                .Select(vehicle => OwnVehicle.Of(vehicle, profile, personalData))],
            [.. own.Where(paper => paper.State != PaperState.Replaced).OrderBy(paper => paper.GivenAt).Select(OwnPaper.Of)],
            ready?.Steps ?? [],
            ready?.GoodUntil);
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
