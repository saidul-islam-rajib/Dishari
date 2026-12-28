using Microsoft.EntityFrameworkCore;
using Platform.Accounts.Domain.Settings;
using Platform.Application;
using Platform.Persistence;

namespace Platform.Accounts.Infrastructure.Persistence;

public sealed class AccountsContext(DbContextOptions<AccountsContext> options)
    : ServiceContext(options, typeof(Setting).Assembly, typeof(AccountsContext).Assembly)
{
    public DbSet<Setting> Settings => Set<Setting>();

    public DbSet<SettingChange> SettingChanges => Set<SettingChange>();

    public DbSet<AuditRecord> AuditRecords => Set<AuditRecord>();
}
