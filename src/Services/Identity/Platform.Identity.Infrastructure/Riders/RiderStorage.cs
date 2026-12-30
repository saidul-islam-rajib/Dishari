using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Identity.Application.Riders;
using Platform.Identity.Domain.Riders;
using Platform.Identity.Infrastructure.Persistence;

namespace Platform.Identity.Infrastructure.Riders;

internal sealed class RiderStore(IdentityContext context) : IRiderStore
{
    public Task LockAsync(Guid accountId, CancellationToken cancellationToken) => context.LockAsync(accountId, cancellationToken);

    public Task<RiderProfile?> FindAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var id = new RiderProfileId(accountId);
        return context.RiderProfiles.SingleOrDefaultAsync(profile => profile.Id == id, cancellationToken);
    }

    public async Task<IReadOnlyList<Vehicle>> ListVehiclesAsync(Guid accountId, CancellationToken cancellationToken) =>
        await context.Vehicles.Where(vehicle => vehicle.AccountId == accountId).ToListAsync(cancellationToken);

    public Task<bool> IsVehicleKnownAsync(VehicleId id, CancellationToken cancellationToken) =>
        context.Vehicles.AnyAsync(vehicle => vehicle.Id == id, cancellationToken);

    public void Add(RiderProfile profile) => context.RiderProfiles.Add(profile);

    public void Add(Vehicle vehicle) => context.Vehicles.Add(vehicle);

    public void Remove(Vehicle vehicle) => context.Vehicles.Remove(vehicle);
}

internal sealed class RiderProfileMapping : IEntityTypeConfiguration<RiderProfile>
{
    public void Configure(EntityTypeBuilder<RiderProfile> builder)
    {
        builder.Property(profile => profile.State).HasConversion<string>();
        builder.Ignore(profile => profile.AccountId);
    }
}

internal sealed class VehicleMapping : IEntityTypeConfiguration<Vehicle>
{
    public void Configure(EntityTypeBuilder<Vehicle> builder)
    {
        builder.HasIndex(vehicle => vehicle.AccountId);
        builder.HasIndex(vehicle => vehicle.PlateIndex);
    }
}
