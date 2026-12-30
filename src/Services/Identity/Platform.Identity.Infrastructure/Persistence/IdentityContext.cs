using Microsoft.EntityFrameworkCore;
using Platform.Access;
using Platform.Identity.Domain;
using Platform.Persistence;
using Platform.Settings;

namespace Platform.Identity.Infrastructure.Persistence;

public sealed class IdentityContext(DbContextOptions<IdentityContext> options)
    : ServiceContext(options, IdentityDomain.Assembly, typeof(IdentityContext).Assembly)
{
    public Task LockAsync(Guid id, CancellationToken cancellationToken) =>
        Database.ExecuteSqlAsync($"select pg_advisory_xact_lock(hashtextextended({id.ToString()}, 0))", cancellationToken);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasKnownSettings().HasKnownRights();
        base.OnModelCreating(modelBuilder);
    }
}
