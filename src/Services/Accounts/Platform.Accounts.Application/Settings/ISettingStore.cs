using Platform.Accounts.Domain.Settings;

namespace Platform.Accounts.Application.Settings;

public interface ISettingStore
{
    Task<Setting?> FindAsync(string key, CancellationToken cancellationToken);

    Task<IReadOnlyList<Setting>> ListAsync(CancellationToken cancellationToken);

    Task<SettingChange?> FindChangeAsync(SettingId settingId, int version, CancellationToken cancellationToken);

    Task<IReadOnlyList<SettingChange>> ListChangesAsync(
        SettingId settingId,
        int beforeVersion,
        int size,
        CancellationToken cancellationToken);

    void Add(Setting setting);

    void Add(SettingChange change);
}
