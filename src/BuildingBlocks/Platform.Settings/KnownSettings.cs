using Microsoft.EntityFrameworkCore;
using Platform.AccountsDecisions.Contracts.Events;
using Platform.Persistence;

namespace Platform.Settings;

public interface IKnownSettings
{
    Task KeepAsync(SettingValueChanged change, CancellationToken cancellationToken);
}

public sealed class KnownSettings<TContext>(TContext context, SettingOptions options) : IKnownSettings, ISettingSource
    where TContext : DbContext
{
    public async Task KeepAsync(SettingValueChanged change, CancellationToken cancellationToken)
    {
        var known = await context.Set<KnownSetting>().FindAsync([change.Key], cancellationToken);

        if (known?.Version >= change.Version)
        {
            return;
        }

        if (known is null)
        {
            context.Add(new KnownSetting { Key = change.Key, Value = change.Value, Version = change.Version });
        }
        else
        {
            known.Value = change.Value;
            known.Version = change.Version;
        }

        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyDictionary<string, string>> ReadAsync(CancellationToken cancellationToken)
    {
        context.UseOwnConnections(SettingOptions.Section, options.Connections!.Value);
        return await context.Set<KnownSetting>().AsNoTracking()
            .ToDictionaryAsync(setting => setting.Key, setting => setting.Value, cancellationToken);
    }
}
