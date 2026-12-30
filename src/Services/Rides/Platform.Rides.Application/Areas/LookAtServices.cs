using FluentValidation;
using Platform.Application;
using Platform.Dangers;
using Platform.Domain;
using Platform.Rides.Domain.Areas;

namespace Platform.Rides.Application.Areas;

public sealed record ServiceHere(
    string Key,
    DoorState State,
    DateTimeOffset? OpensAt,
    string? Note,
    int Seats,
    bool TakesLuggage,
    IReadOnlyDictionary<string, RideKindText> Texts);

public sealed record LookAtServices(double Latitude, double Longitude) : IQuery<IReadOnlyList<ServiceHere>>
{
    public static AccessRule Access => AccessRule.Anyone;
}

public sealed class LookAtServicesValidator : AbstractValidator<LookAtServices>
{
    public LookAtServicesValidator() =>
        RuleFor(request => request).Must(request => new Place(request.Latitude, request.Longitude).IsReal)
            .WithName("place").WithErrorCode(RequestErrorCodes.OutOfRange);
}

public sealed class LookAtServicesHandler(IRideKinds kinds, RideDoor door)
    : IRequestHandler<LookAtServices, IReadOnlyList<ServiceHere>>
{
    public async Task<Result<IReadOnlyList<ServiceHere>>> HandleAsync(LookAtServices request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var doors = await door.LookAsync(
            kinds.All.Select(kind => kind.Key), Place.Create(request.Latitude, request.Longitude), cancellationToken);
        return Result.Success<IReadOnlyList<ServiceHere>>(
        [
            .. kinds.All.Select(kind => new ServiceHere(
                kind.Key,
                doors[kind.Key].State,
                doors[kind.Key].OpensAt,
                doors[kind.Key].Note,
                kind.Seats,
                kind.TakesLuggage,
                kind.Texts)),
        ]);
    }
}
