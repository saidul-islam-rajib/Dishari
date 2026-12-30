using Platform.Application;
using Platform.Domain;
using Platform.Identity.Application.Papers;
using Platform.Identity.Application.People;
using Platform.Identity.Application.Rules;
using Platform.Identity.Domain.Papers;
using Platform.Identity.Domain.Riders;

namespace Platform.Identity.Application.Riders;

public sealed record CardVehicle(string Kind, string Brand, string Model, string Color);

public sealed record RiderCard(Guid AccountId, string FirstName, CardVehicle Vehicle, DateOnly RiderSince);

public sealed record ReadRiderCard(Guid Id) : IQuery<RiderCard>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class ReadRiderCardHandler(
    IRiderStore riders, IPersonStore people, IPaperCatalog catalog, IPersonalData personalData, LocalCalendar calendar)
    : IRequestHandler<ReadRiderCard, RiderCard>
{
    public async Task<Result<RiderCard>> HandleAsync(ReadRiderCard request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (await riders.FindAsync(request.Id, cancellationToken) is not { Standing.MayRide: true, DecidedAt: { } since } rider
            || (await riders.ListVehiclesAsync(request.Id, cancellationToken))
                .SingleOrDefault(vehicle => vehicle.Id == rider.VehicleInUse) is not { } used
            || await people.FindAsync(request.Id, cancellationToken) is not { } person)
        {
            return new Error(RiderErrorCodes.NotFound, ErrorKind.NotFound, "id");
        }

        return new RiderCard(
            request.Id,
            catalog.FirstNameOf(personalData.Reveal(person.NameContent)),
            new CardVehicle(used.Kind, used.Brand, used.Model, used.Color),
            DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(since, calendar.Zone).DateTime));
    }
}

public sealed record ViewRiderFace(Guid Id) : IQuery<PictureView>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class ViewRiderFaceHandler(
    IRiderStore riders, IPaperStore papers, IPaperCatalog catalog, IPersonalData personalData)
    : IRequestHandler<ViewRiderFace, PictureView>
{
    public async Task<Result<PictureView>> HandleAsync(ViewRiderFace request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var isShown = await riders.FindAsync(request.Id, cancellationToken) is { Standing.MayRide: true };
        var faces = isShown
            ? await papers.ListAcceptedPicturesAsync(catalog.Face.Key, [request.Id], cancellationToken)
            : new Dictionary<Guid, Guid>();
        return faces.TryGetValue(request.Id, out var id)
            && await papers.FindPictureAsync(new PaperPictureId(id), cancellationToken) is { } picture
                ? new PictureView(picture.Format, personalData.RevealBytes(picture.Content))
                : new Error(RiderErrorCodes.NotFound, ErrorKind.NotFound, "id");
    }
}
