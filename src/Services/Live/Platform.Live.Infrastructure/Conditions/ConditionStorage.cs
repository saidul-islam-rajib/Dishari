using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Dangers.Catalog;
using Platform.Live.Application.Conditions;
using Platform.Live.Domain.Conditions;
using Platform.Live.Infrastructure.Persistence;

namespace Platform.Live.Infrastructure.Conditions;

internal sealed class ConditionStore(LiveContext context) : IConditionStore
{
    public async Task<IReadOnlyDictionary<string, Condition>> ReadAsync(CancellationToken cancellationToken) =>
        await context.Conditions.AsNoTracking().ToDictionaryAsync(condition => condition.Key, cancellationToken);

    public Task<Condition?> FindAsync(string key, CancellationToken cancellationToken) =>
        context.Conditions.SingleOrDefaultAsync(condition => condition.Key == key, cancellationToken);

    public void Add(Condition condition) => context.Conditions.Add(condition);
}

internal sealed class ConditionMapping : IEntityTypeConfiguration<Condition>
{
    public void Configure(EntityTypeBuilder<Condition> builder) => builder.HasIndex(condition => condition.Key).IsUnique();
}

public sealed class ConditionFile : IConditionCatalog
{
    private const string Resource = "conditions.json";

    public ConditionFile()
        : this(CatalogFiles.Read<ConditionDefinition[]>(typeof(ConditionFile).Assembly, Resource))
    {
    }

    public ConditionFile(IReadOnlyList<ConditionDefinition> conditions)
    {
        ArgumentNullException.ThrowIfNull(conditions);
        All = conditions.All(condition => condition.IsComplete)
            && conditions.DistinctBy(condition => condition.Key).Count() == conditions.Count
                ? conditions
                : throw new InvalidOperationException("A condition is incomplete or there twice.");
    }

    public IReadOnlyList<ConditionDefinition> All { get; }
}
