using Microsoft.EntityFrameworkCore;
using Platform.Access;
using Platform.Live.Domain;
using Platform.Live.Domain.DangerTypes;
using Platform.Persistence;
using Platform.Settings;

namespace Platform.Live.Infrastructure.Persistence;

public sealed class LiveContext(DbContextOptions<LiveContext> options)
    : ServiceContext(options, LiveDomain.Assembly, typeof(LiveContext).Assembly)
{
    internal DbSet<DangerType> DangerTypes => Set<DangerType>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasKnownSettings().HasKnownRights();
        base.OnModelCreating(modelBuilder);
    }
}
