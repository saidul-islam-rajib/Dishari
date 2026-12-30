using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Identity.Application.Papers;
using Platform.Identity.Application.Rules;
using Platform.Identity.Domain.Papers;
using Platform.Identity.Domain.Riders;

namespace Platform.Identity.Application.Riders;

public sealed record SaveVehicle : ICommand<OwnRider>
{
    public static AccessRule Access => AccessRule.SignedIn;

    public Guid Id { get; init; }

    public string? Kind { get; init; }

    public string? Brand { get; init; }

    public string? Model { get; init; }

    public string? Color { get; init; }

    public int Year { get; init; }

    public string? Plate { get; init; }

    public bool IsOwn { get; init; }
}

public sealed class SaveVehicleValidator : AbstractValidator<SaveVehicle>
{
    public const int LongestText = 60;
    public const int LongestPlate = 40;
    public const int ShortestPlate = 4;
    public const int OldestYear = 1950;

    public SaveVehicleValidator(TimeProvider clock)
    {
        RuleFor(request => request.Id).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.Brand).Cascade(CascadeMode.Stop)
            .NotEmpty().WithErrorCode(RequestErrorCodes.Required)
            .MaximumLength(LongestText).WithErrorCode(RequestErrorCodes.TooLong);
        RuleFor(request => request.Model).Cascade(CascadeMode.Stop)
            .NotEmpty().WithErrorCode(RequestErrorCodes.Required)
            .MaximumLength(LongestText).WithErrorCode(RequestErrorCodes.TooLong);
        RuleFor(request => request.Color).Cascade(CascadeMode.Stop)
            .NotEmpty().WithErrorCode(RequestErrorCodes.Required)
            .MaximumLength(LongestText).WithErrorCode(RequestErrorCodes.TooLong);
        RuleFor(request => request.Year).Must(year => year >= OldestYear && year <= clock.GetUtcNow().Year + 1)
            .WithErrorCode(RequestErrorCodes.OutOfRange);
        RuleFor(request => request.Plate).Cascade(CascadeMode.Stop)
            .NotEmpty().WithErrorCode(RequestErrorCodes.Required)
            .MaximumLength(LongestPlate).WithErrorCode(RequestErrorCodes.TooLong)
            .Must(plate => PlainText.Compare(plate) is { Length: >= ShortestPlate } text && text.Any(char.IsAsciiDigit))
            .WithErrorCode(RequestErrorCodes.WrongFormat);
    }
}

public sealed class SaveVehicleHandler(
    IRiderStore riders,
    IPaperStore papers,
    OwnRiderRoom room,
    VehicleNeedsReader needs,
    ISettings settings,
    IPersonalData personalData,
    TimeProvider clock) : IRequestHandler<SaveVehicle, OwnRider>
{
    public async Task<Result<OwnRider>> HandleAsync(SaveVehicle request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var found = await room.FindAsync(cancellationToken);

        if (!found.Succeeded)
        {
            return Result.Failure<OwnRider>(found.Errors);
        }

        if (found.Value.IsBeingChecked)
        {
            return new Error(RiderErrorCodes.BeingChecked, ErrorKind.Conflict);
        }

        var vehicles = await riders.ListVehiclesAsync(room.AccountId, cancellationToken);
        var id = new VehicleId(request.Id);
        var known = vehicles.SingleOrDefault(vehicle => vehicle.Id == id);

        if (await needs.FindAsync(request.Kind, cancellationToken) is not { } kind || (!kind.IsOffered && known?.Kind != request.Kind))
        {
            return new Error(RiderErrorCodes.UnknownVehicle, ErrorKind.Invalid, "kind");
        }

        var details = new VehicleDetails
        {
            Kind = kind.Vehicle,
            Brand = PlainText.Clean(request.Brand),
            Model = PlainText.Clean(request.Model),
            Color = PlainText.Clean(request.Color),
            Year = request.Year,
            IsOwn = request.IsOwn,
            PlateContent = personalData.Protect(PlainText.Clean(request.Plate)),
            PlateIndex = personalData.Index(PlainText.Compare(request.Plate)),
        };

        if (known is not null)
        {
            if (!known.LooksLike(details) && await IsFixedAsync(known, cancellationToken))
            {
                return new Error(RiderErrorCodes.VehicleFixed, ErrorKind.Conflict);
            }

            known.Change(details);
            return await room.ShowAsync(found.Value, vehicles, cancellationToken);
        }

        if (await riders.IsVehicleKnownAsync(id, cancellationToken))
        {
            return new Error(RiderErrorCodes.UnknownVehicle, ErrorKind.NotFound, "id");
        }

        var most = (await settings.ReadAsync(cancellationToken)).WholeNumber(IdentitySettings.MostVehicles);

        if (vehicles.Count >= most)
        {
            return new Error(RiderErrorCodes.TooManyVehicles, ErrorKind.Conflict);
        }

        var added = new Vehicle(id, room.AccountId, details, clock.GetUtcNow());
        riders.Add(added);

        if (found.Value.VehicleInUse is null)
        {
            found.Value.Use(id);
        }

        return await room.ShowAsync(found.Value, [.. vehicles, added], cancellationToken);
    }

    private async Task<bool> IsFixedAsync(Vehicle vehicle, CancellationToken cancellationToken) =>
        (await papers.ListAsync(room.AccountId, cancellationToken))
            .Any(paper => paper.VehicleId == vehicle.Id && paper.State is (PaperState.Waiting or PaperState.Accepted));
}

public sealed record UseVehicle(Guid Id) : ICommand<OwnRider>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class UseVehicleHandler(IRiderStore riders, OwnRiderRoom room) : IRequestHandler<UseVehicle, OwnRider>
{
    public async Task<Result<OwnRider>> HandleAsync(UseVehicle request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var found = await room.FindVehicleAsync(riders, request.Id, cancellationToken);

        if (!found.Succeeded)
        {
            return Result.Failure<OwnRider>(found.Errors);
        }

        found.Value.Profile.Use(found.Value.Vehicle.Id);
        return await room.ShowAsync(found.Value.Profile, found.Value.All, cancellationToken);
    }
}

public sealed record RemoveVehicle(Guid Id) : ICommand<OwnRider>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class RemoveVehicleHandler(IRiderStore riders, IPaperStore papers, OwnRiderRoom room)
    : IRequestHandler<RemoveVehicle, OwnRider>
{
    public async Task<Result<OwnRider>> HandleAsync(RemoveVehicle request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var found = await room.FindVehicleAsync(riders, request.Id, cancellationToken);

        if (!found.Succeeded)
        {
            return Result.Failure<OwnRider>(found.Errors);
        }

        var (profile, vehicle, all) = found.Value;

        if (profile.VehicleInUse == vehicle.Id)
        {
            return new Error(RiderErrorCodes.VehicleInUse, ErrorKind.Conflict, "id");
        }

        await papers.RemoveOfVehicleAsync(vehicle.Id, cancellationToken);
        riders.Remove(vehicle);
        return await room.ShowAsync(profile, [.. all.Where(other => other != vehicle)], cancellationToken);
    }
}

public sealed record FoundVehicle(RiderProfile Profile, Vehicle Vehicle, IReadOnlyList<Vehicle> All);

internal static class VehicleSearch
{
    public static async Task<Result<FoundVehicle>> FindVehicleAsync(
        this OwnRiderRoom room, IRiderStore riders, Guid id, CancellationToken cancellationToken)
    {
        var found = await room.FindAsync(cancellationToken);

        if (!found.Succeeded)
        {
            return Result.Failure<FoundVehicle>(found.Errors);
        }

        if (found.Value.IsBeingChecked)
        {
            return new Error(RiderErrorCodes.BeingChecked, ErrorKind.Conflict);
        }

        var vehicles = await riders.ListVehiclesAsync(room.AccountId, cancellationToken);
        return vehicles.SingleOrDefault(vehicle => vehicle.Id.Value == id) is { } vehicle
            ? new FoundVehicle(found.Value, vehicle, vehicles)
            : new Error(RiderErrorCodes.UnknownVehicle, ErrorKind.NotFound, "id");
    }
}
