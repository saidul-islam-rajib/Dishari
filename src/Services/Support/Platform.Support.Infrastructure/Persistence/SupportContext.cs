using Microsoft.EntityFrameworkCore;
using Platform.Access;
using Platform.Persistence;
using Platform.Settings;
using Platform.Support.Domain;
using Platform.Support.Domain.Contacts;
using Platform.Support.Domain.Numbers;

namespace Platform.Support.Infrastructure.Persistence;

public sealed class SupportContext(DbContextOptions<SupportContext> options)
    : ServiceContext(options, SupportDomain.Assembly, typeof(SupportContext).Assembly)
{
    internal DbSet<CheckedNumber> CheckedNumbers => Set<CheckedNumber>();

    internal DbSet<EmergencyContact> EmergencyContacts => Set<EmergencyContact>();

    internal DbSet<ContactAsk> ContactAsks => Set<ContactAsk>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasKnownSettings().HasKnownRights();
        base.OnModelCreating(modelBuilder);
    }
}
