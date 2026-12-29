using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Live.Application.DangerTypes;
using Platform.Live.Domain.DangerTypes;
using Platform.Live.Infrastructure.Persistence;

namespace Platform.Live.Infrastructure.DangerTypes;

internal sealed class DangerTypeStore(LiveContext context) : IDangerTypeStore
{
    public async Task<IReadOnlyDictionary<string, DangerType>> ReadAsync(CancellationToken cancellationToken) =>
        await context.DangerTypes.AsNoTracking().ToDictionaryAsync(type => type.Key, cancellationToken);

    public Task<DangerType?> FindAsync(string key, CancellationToken cancellationToken) =>
        context.DangerTypes.SingleOrDefaultAsync(type => type.Key == key, cancellationToken);

    public void Add(DangerType type) => context.DangerTypes.Add(type);
}

internal sealed class DangerTypeMapping : IEntityTypeConfiguration<DangerType>
{
    public void Configure(EntityTypeBuilder<DangerType> builder) => builder.HasIndex(type => type.Key).IsUnique();
}
