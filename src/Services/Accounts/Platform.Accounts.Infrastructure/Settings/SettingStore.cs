using Microsoft.EntityFrameworkCore;
using Platform.Accounts.Application.Settings;
using Platform.Accounts.Domain.Settings;
using Platform.Accounts.Infrastructure.Persistence;
using Platform.Persistence;
using Platform.Settings;

namespace Platform.Accounts.Infrastructure.Settings;

internal sealed class SettingStore(AccountsContext context, SettingOptions options) : ISettingStore, ISettingSource
{
    public Task LockAsync(IReadOnlyList<string> keys, CancellationToken cancellationToken) =>
        context.Settings
            .FromSql($"select *, xmin from settings where key = any({keys.ToArray()}) order by key for update")
            .AsNoTracking()
            .LoadAsync(cancellationToken);

    public Task<IReadOnlyDictionary<string, string>> ReadAsync(CancellationToken cancellationToken)
    {
        context.UseOwnConnections(SettingOptions.Section, options.Connections!.Value);
        return ReadValuesAsync(cancellationToken);
    }

    public async Task<IReadOnlyDictionary<string, string>> ReadValuesAsync(CancellationToken cancellationToken) =>
        await context.Settings.AsNoTracking()
            .ToDictionaryAsync(setting => setting.Key, setting => setting.Value, cancellationToken);

    public Task<Setting?> FindAsync(string key, CancellationToken cancellationToken) =>
        context.Settings.SingleOrDefaultAsync(setting => setting.Key == key, cancellationToken);

    public async Task<IReadOnlyList<Setting>> ListAsync(CancellationToken cancellationToken) =>
        await context.Settings.AsNoTracking().OrderBy(setting => setting.Key).ToListAsync(cancellationToken);

    public Task<SettingChange?> FindChangeAsync(SettingId settingId, int version, CancellationToken cancellationToken) =>
        context.SettingChanges.AsNoTracking().SingleOrDefaultAsync(
            change => change.SettingId == settingId && change.Version == version,
            cancellationToken);

    public async Task<IReadOnlyList<SettingChange>> ListChangesAsync(
        SettingId settingId,
        int beforeVersion,
        int size,
        CancellationToken cancellationToken) =>
        await context.SettingChanges.AsNoTracking()
            .Where(change => change.SettingId == settingId && change.Version < beforeVersion)
            .OrderByDescending(change => change.Version)
            .Take(size)
            .ToListAsync(cancellationToken);

    public void Add(Setting setting) => context.Settings.Add(setting);

    public void Add(SettingChange change) => context.SettingChanges.Add(change);
}
