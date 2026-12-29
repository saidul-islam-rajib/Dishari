using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.Settings.Contracts;

namespace Platform.Settings;

internal sealed class CurrentSettings(
    IReadOnlyList<DeclaredSetting> declared,
    IServiceScopeFactory scopes,
    SettingOptions options,
    TimeProvider clock) : ISettings
{
    private volatile Snapshot? _latest;

    public async Task<SettingValues> ReadAsync(CancellationToken cancellationToken)
    {
        if (_latest is { } latest && clock.GetElapsedTime(latest.ReadAt) < options.RefreshAfter)
        {
            return latest.Values;
        }

        var readAt = clock.GetTimestamp();
        await using var scope = scopes.CreateAsyncScope();
        var stored = await scope.ServiceProvider.GetRequiredService<ISettingSource>().ReadAsync(cancellationToken);
        var values = declared.ToDictionary(setting => setting.Key, setting => setting.Default);

        foreach (var (key, value) in stored)
        {
            values[key] = value;
        }

        var snapshot = new Snapshot(new SettingValues(values), readAt);
        _latest = snapshot;
        return snapshot.Values;
    }

    private sealed record Snapshot(SettingValues Values, long ReadAt);
}
