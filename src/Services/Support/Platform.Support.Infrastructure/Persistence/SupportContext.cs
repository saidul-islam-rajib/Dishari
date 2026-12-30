using Microsoft.EntityFrameworkCore;
using Platform.Access;
using Platform.Persistence;
using Platform.Settings;
using Platform.Support.Domain;
using Platform.Support.Domain.Numbers;

namespace Platform.Support.Infrastructure.Persistence;

public sealed class SupportContext(DbContextOptions<SupportContext> options)
    : ServiceContext(options, SupportDomain.Assembly, typeof(SupportContext).Assembly)
{
    internal DbSet<CheckedNumber> CheckedNumbers => Set<CheckedNumber>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasKnownSettings().HasKnownRights();
        base.OnModelCreating(modelBuilder);
    }
}
