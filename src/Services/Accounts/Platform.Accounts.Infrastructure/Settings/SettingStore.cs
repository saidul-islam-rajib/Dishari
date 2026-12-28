using Microsoft.EntityFrameworkCore;
using Platform.Accounts.Application.Settings;
using Platform.Accounts.Domain.Settings;
using Platform.Accounts.Infrastructure.Persistence;

namespace Platform.Accounts.Infrastructure.Settings;

internal sealed class SettingStore(AccountsContext context) : ISettingStore
{
    public Task<Setting?> FindAsync(string key, CancellationToken cancellationToken) =>
        context.Settings.SingleOrDefaultAsync(setting => setting.Key == key, cancellationToken);

    public async Task<IReadOnlyList<Setting>> ListAsync(CancellationToken cancellationToken) =>
        await context.Settings.AsNoTracking().OrderBy(setting => setting.Key).ToListAsync(cancellationToken);

    public void Add(Setting setting) => context.Settings.Add(setting);
}
