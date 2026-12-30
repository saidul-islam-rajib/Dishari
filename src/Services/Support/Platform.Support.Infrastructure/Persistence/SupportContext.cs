using Microsoft.EntityFrameworkCore;
using Platform.Access;
using Platform.Persistence;
using Platform.Settings;
using Platform.Support.Domain;
using Platform.Support.Domain.Alerts;
using Platform.Support.Domain.Contacts;
using Platform.Support.Domain.Numbers;

namespace Platform.Support.Infrastructure.Persistence;

public sealed class SupportContext(DbContextOptions<SupportContext> options)
    : ServiceContext(options, SupportDomain.Assembly, typeof(SupportContext).Assembly)
{
    internal DbSet<CheckedNumber> CheckedNumbers => Set<CheckedNumber>();

    internal DbSet<EmergencyContact> EmergencyContacts => Set<EmergencyContact>();

    internal DbSet<ContactAsk> ContactAsks => Set<ContactAsk>();

    internal DbSet<EmergencyAlert> EmergencyAlerts => Set<EmergencyAlert>();

    internal DbSet<AlertMessage> AlertMessages => Set<AlertMessage>();

    internal DbSet<AlertStep> AlertSteps => Set<AlertStep>();

    internal DbSet<DutyMember> DutyMembers => Set<DutyMember>();

    public Task LockAsync(Guid id, CancellationToken cancellationToken) =>
        Database.ExecuteSqlAsync($"select pg_advisory_xact_lock(hashtextextended({id.ToString()}, 0))", cancellationToken);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasKnownSettings().HasKnownRights();
        base.OnModelCreating(modelBuilder);
    }
}
