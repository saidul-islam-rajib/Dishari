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

    public async Task<LaneScore> SumLanesAsync(CancellationToken cancellationToken)
    {
        var sums = await context.RoadRides
            .GroupBy(_ => 1)
            .Select(rides => new
            {
                SureRight = rides.Sum(ride => ride.Lane.SureRight),
                SureWrong = rides.Sum(ride => ride.Lane.SureWrong),
                UnsureRight = rides.Sum(ride => ride.Lane.UnsureRight),
                UnsureWrong = rides.Sum(ride => ride.Lane.UnsureWrong),
            })
            .SingleOrDefaultAsync(cancellationToken);
        return sums is null
            ? LaneScore.Nothing
            : new LaneScore(sums.SureRight, sums.SureWrong, sums.UnsureRight, sums.UnsureWrong);
    }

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

internal sealed class RoadRideMapping : IEntityTypeConfiguration<RoadRide>
{
    public void Configure(EntityTypeBuilder<RoadRide> builder) => builder.ComplexProperty(ride => ride.Lane);
}
