using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Identity.Application.Access;
using Platform.Identity.Application.People;
using Platform.Identity.Application.Riders;
using Platform.Identity.Domain.Riders;

namespace Platform.Identity.Application.Checks;

public sealed record RiderRow(
    Guid AccountId, string Name, string? Vehicle, string? Plate, string City, RiderState State, bool MayRide, DateTimeOffset OpenedAt)
    : IPersonRecord;

public sealed record RiderFilter(Guid? After, RiderState? State, byte[]? PlateIndex);

public sealed record ListRiderAccounts(Guid? After, int? Size, RiderState? State, string? Plate) : IQuery<Page<RiderRow>>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.CheckPapers);
}

public sealed class ListRiderAccountsValidator : AbstractValidator<ListRiderAccounts>
{
    private const int LongestPlate = 60;

    public ListRiderAccountsValidator()
    {
        RuleFor(request => request.Size).IsPageSize();
        RuleFor(request => request.State).IsInEnum().WithErrorCode(RequestErrorCodes.WrongFormat);
        RuleFor(request => request.Plate).MaximumLength(LongestPlate).WithErrorCode(RequestErrorCodes.TooLong);
    }
}

public sealed class ListRiderAccountsHandler(ICheckStore checks, IPersonStore people, IPersonalData personalData)
    : IRequestHandler<ListRiderAccounts, Page<RiderRow>>
{
    public async Task<Result<Page<RiderRow>>> HandleAsync(ListRiderAccounts request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var size = request.Size ?? PageSize.Default;
        var plate = PlainText.Compare(request.Plate);
        var filter = new RiderFilter(request.After, request.State, plate.Length == 0 ? null : personalData.Index(plate));
        var riders = await checks.ListRidersAsync(filter, size + 1, cancellationToken);
        Guid[] accounts = [.. riders.Select(rider => rider.AccountId)];
        var names = await people.ListAsync(accounts, cancellationToken);
        var vehicles = (await checks.ListVehiclesAsync(accounts, cancellationToken)).ToDictionary(vehicle => vehicle.Id);

        return riders.Select(rider =>
        {
            var vehicle = rider.VehicleInUse is { } id ? vehicles.GetValueOrDefault(id) : null;
            return new RiderRow(
                rider.AccountId,
                personalData.Reveal(names[rider.AccountId].NameContent),
                vehicle?.Kind,
                vehicle is null ? null : personalData.Reveal(vehicle.PlateContent),
                rider.City,
                rider.State,
                rider.Standing.MayRide,
                rider.OpenedAt);
        }).ToPage(size);
    }
}
