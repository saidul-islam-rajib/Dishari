using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Identity.Application.Riders;
using Platform.Identity.Domain.Riders;
using Platform.Identity.Infrastructure.Persistence;
using Platform.Persistence;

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

    public async Task<IReadOnlyList<Guid>> ListDueAsync(
        DateTimeOffset today, bool areWorkPhotosOn, int most, CancellationToken cancellationToken)
    {
        var changed = await context.VehicleRules.MaxAsync(rule => (DateTimeOffset?)rule.ChangedAt, cancellationToken);
        var limit = changed > today ? changed.Value : today;
        var due = await context.RiderProfiles
            .Where(profile => profile.State == RiderState.Approved
                && (profile.StandingAt == null
                    || profile.StandingAt < limit
                    || (areWorkPhotosOn
                        ? !context.WorkPhotos.Any(photo => (Guid)(object)photo.Id == (Guid)(object)profile.Id)
                        : context.WorkPhotos.Any(photo =>
                            (Guid)(object)photo.Id == (Guid)(object)profile.Id && photo.OffReason == null))))
            .OrderBy(profile => profile.StandingAt).Select(profile => profile.Id).Take(most).ToListAsync(cancellationToken);
        return [.. due.Select(id => id.Value)];
    }

    public async Task ForgetAccountAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var id = new RiderProfileId(accountId);
        await context.Vehicles.Where(vehicle => vehicle.AccountId == accountId).ExecuteDeleteAsync(cancellationToken);
        await context.RiderProfiles.Where(profile => profile.Id == id).ExecuteDeleteAsync(cancellationToken);
        await context.RiderProfiles.Where(profile => profile.DecidedBy == accountId)
            .ExecuteUpdateAsync(profile => profile.SetProperty(entity => entity.DecidedBy, (Guid?)null), cancellationToken);
    }

    public void Add(RiderProfile profile) => context.RiderProfiles.Add(profile);

    public void Add(Vehicle vehicle) => context.Vehicles.Add(vehicle);

    public void Remove(Vehicle vehicle) => context.Vehicles.Remove(vehicle);
}

internal sealed class RiderProfileMapping : IEntityTypeConfiguration<RiderProfile>
{
    public void Configure(EntityTypeBuilder<RiderProfile> builder)
    {
        builder.Property(profile => profile.State).HasConversion<string>();
        builder.Property(profile => profile.Standing).HasJson();
        builder.HasIndex(profile => new { profile.State, profile.StandingAt });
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
