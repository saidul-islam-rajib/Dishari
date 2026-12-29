using Microsoft.EntityFrameworkCore;
using Platform.Access;
using Platform.Live.Domain;
using Platform.Persistence;
using Platform.Settings;

namespace Platform.Live.Infrastructure.Persistence;

public sealed class LiveContext(DbContextOptions<LiveContext> options)
    : ServiceContext(options, LiveDomain.Assembly, typeof(LiveContext).Assembly)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasKnownSettings().HasKnownRights();
        base.OnModelCreating(modelBuilder);
    }
}
