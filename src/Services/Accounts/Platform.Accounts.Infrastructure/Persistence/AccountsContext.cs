using Microsoft.EntityFrameworkCore;
using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Domain.Ages;
using Platform.Accounts.Domain.Agreements;
using Platform.Accounts.Domain.Codes;
using Platform.Accounts.Domain.Memberships;
using Platform.Accounts.Domain.Messages;
using Platform.Accounts.Domain.Phones;
using Platform.Accounts.Domain.QuickKeys;
using Platform.Accounts.Domain.Recoveries;
using Platform.Accounts.Domain.RideNumbers;
using Platform.Accounts.Domain.Roles;
using Platform.Accounts.Domain.SecondLocks;
using Platform.Accounts.Domain.Sessions;
using Platform.Accounts.Domain.Settings;
using Platform.Accounts.Domain.Staff;
using Platform.Accounts.Infrastructure.Access;
using Platform.Application;
using Platform.Persistence;

namespace Platform.Accounts.Infrastructure.Persistence;

public sealed class AccountsContext(DbContextOptions<AccountsContext> options)
    : ServiceContext(options, typeof(Setting).Assembly, typeof(AccountsContext).Assembly)
{
    public DbSet<Setting> Settings => Set<Setting>();

    public DbSet<SettingChange> SettingChanges => Set<SettingChange>();

    public DbSet<AuditRecord> AuditRecords => Set<AuditRecord>();

    public DbSet<Phone> Phones => Set<Phone>();

    public DbSet<Account> Accounts => Set<Account>();

    public DbSet<BlockedContact> BlockedContacts => Set<BlockedContact>();

    public DbSet<CodeRequest> CodeRequests => Set<CodeRequest>();

    public DbSet<SentMessage> SentMessages => Set<SentMessage>();

    public DbSet<RideMeeting> RideMeetings => Set<RideMeeting>();

    public DbSet<Session> Sessions => Set<Session>();

    public DbSet<Recovery> Recoveries => Set<Recovery>();

    public DbSet<SecondLock> SecondLocks => Set<SecondLock>();

    public DbSet<QuickKey> QuickKeys => Set<QuickKey>();

    public DbSet<Role> Roles => Set<Role>();

    public DbSet<RoleGrant> RoleGrants => Set<RoleGrant>();

    public DbSet<AgreementAnswer> AgreementAnswers => Set<AgreementAnswer>();

    public DbSet<Membership> Memberships => Set<Membership>();

    public DbSet<AccountAge> AccountAges => Set<AccountAge>();

    public DbSet<StaffMember> Staff => Set<StaffMember>();

    public DbSet<DeclaredPermission> DeclaredPermissions => Set<DeclaredPermission>();

    public DbSet<RightsStamp> RightsStamps => Set<RightsStamp>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.UseOpenIddict();
        base.OnModelCreating(modelBuilder);
    }
}
