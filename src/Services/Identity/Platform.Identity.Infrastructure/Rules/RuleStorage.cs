using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Platform.Identity.Application.Rules;
using Platform.Identity.Domain.Rules;
using Platform.Identity.Infrastructure.Persistence;
using Platform.Persistence;

namespace Platform.Identity.Infrastructure.Rules;

internal sealed class RuleStore(IdentityContext context) : IRuleStore
{
    public async Task<IReadOnlyList<VehicleRule>> ListAsync(CancellationToken cancellationToken) =>
        await context.VehicleRules.AsNoTracking().ToListAsync(cancellationToken);

    public Task<VehicleRule?> FindAsync(string vehicle, CancellationToken cancellationToken) =>
        context.VehicleRules.SingleOrDefaultAsync(rule => rule.Vehicle == vehicle, cancellationToken);

    public void Add(VehicleRule rule) => context.VehicleRules.Add(rule);
}

internal sealed class VehicleRuleMapping : IEntityTypeConfiguration<VehicleRule>
{
    public void Configure(EntityTypeBuilder<VehicleRule> builder)
    {
        builder.Property(rule => rule.Papers).HasJson();
        builder.HasIndex(rule => rule.Vehicle).IsUnique();
    }
}
