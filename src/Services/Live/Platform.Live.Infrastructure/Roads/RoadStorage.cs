using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Live.Application.Roads;
using Platform.Live.Domain.Roads;
using Platform.Live.Infrastructure.Persistence;
using Platform.Persistence;

namespace Platform.Live.Infrastructure.Roads;

internal sealed class RoadStore(LiveContext context) : IRoadStore
{
    public async Task<IReadOnlyList<RoadLine>> ListAsync(CancellationToken cancellationToken) =>
        await context.RoadLines.AsNoTracking().OrderBy(line => line.Id).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<RoadLine>> ListToChangeAsync(CancellationToken cancellationToken) =>
        await context.RoadLines.OrderBy(line => line.Id).ToListAsync(cancellationToken);

    public Task<RoadLine?> FindAsync(RoadLineId id, CancellationToken cancellationToken) =>
        context.RoadLines.SingleOrDefaultAsync(line => line.Id == id, cancellationToken);

    public Task<RoadRide?> FindRideAsync(RoadRideId id, CancellationToken cancellationToken) =>
        context.RoadRides.AsNoTracking().SingleOrDefaultAsync(ride => ride.Id == id, cancellationToken);

    public void Add(RoadLine line) => context.RoadLines.Add(line);

    public void Add(RoadRide ride) => context.RoadRides.Add(ride);

    public void Remove(RoadLine line) => context.RoadLines.Remove(line);
}

internal sealed class RoadLineMapping : IEntityTypeConfiguration<RoadLine>
{
    public void Configure(EntityTypeBuilder<RoadLine> builder)
    {
        builder.Property(line => line.Road).HasConversion<string>();
        builder.Property(line => line.Height).HasConversion<string>();
        builder.Property(line => line.Points).HasJson();
        builder.Property(line => line.Lanes!).HasJson().IsRequired(false);
    }
}
