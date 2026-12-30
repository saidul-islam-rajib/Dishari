using Microsoft.EntityFrameworkCore;
using Platform.Application;
using Platform.Identity.Domain.Riders;
using Platform.Identity.Infrastructure.Persistence;

namespace Platform.Identity.Infrastructure.OwnParts;

internal sealed class IdentityParts(IdentityContext context, IPersonalData personalData) : IOwnParts
{
    public IReadOnlyCollection<Type> Entities { get; } = [typeof(RiderProfile), typeof(Vehicle)];

    public async Task<IReadOnlyDictionary<string, object>> ReadAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var id = new RiderProfileId(accountId);
        return new Dictionary<string, object>
        {
            ["riderAccount"] = (await context.RiderProfiles.AsNoTracking()
                    .Where(profile => profile.Id == id)
                    .ToListAsync(cancellationToken))
                .Select(profile => new
                {
                    profile.City,
                    Name = personalData.Reveal(profile.NameContent),
                    profile.InvitedBy,
                    profile.State,
                    profile.OpenedAt,
                }),
            ["vehicles"] = (await context.Vehicles.AsNoTracking()
                    .Where(vehicle => vehicle.AccountId == accountId)
                    .OrderBy(vehicle => vehicle.AddedAt)
                    .ToListAsync(cancellationToken))
                .Select(vehicle => new
                {
                    vehicle.Kind,
                    vehicle.Brand,
                    vehicle.Model,
                    vehicle.Color,
                    vehicle.Year,
                    Plate = personalData.Reveal(vehicle.PlateContent),
                    vehicle.IsOwn,
                    vehicle.AddedAt,
                }),
        };
    }
}
