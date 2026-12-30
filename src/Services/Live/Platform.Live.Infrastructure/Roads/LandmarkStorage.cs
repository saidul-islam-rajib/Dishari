using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Live.Application.Roads;
using Platform.Live.Domain.Roads;
using Platform.Live.Infrastructure.Persistence;

namespace Platform.Live.Infrastructure.Roads;

internal sealed class LandmarkStore(LiveContext context) : ILandmarkStore
{
    public async Task<IReadOnlyList<Landmark>> ListAsync(CancellationToken cancellationToken) =>
        await context.Landmarks.AsNoTracking()
            .OrderBy(landmark => landmark.Name).ThenBy(landmark => landmark.Id)
            .ToListAsync(cancellationToken);

    public Task<Landmark?> FindAsync(LandmarkId id, CancellationToken cancellationToken) =>
        context.Landmarks.SingleOrDefaultAsync(landmark => landmark.Id == id, cancellationToken);

    public void Add(Landmark landmark) => context.Landmarks.Add(landmark);

    public void Remove(Landmark landmark) => context.Landmarks.Remove(landmark);
}

internal sealed class LandmarkMapping : IEntityTypeConfiguration<Landmark>
{
    public void Configure(EntityTypeBuilder<Landmark> builder) => builder.Ignore(landmark => landmark.Position);
}
