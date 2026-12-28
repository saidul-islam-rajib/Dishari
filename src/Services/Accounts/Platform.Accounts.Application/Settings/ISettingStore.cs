using Platform.Accounts.Domain.Settings;

namespace Platform.Accounts.Application.Settings;

public interface ISettingStore
{
    Task<Setting?> FindAsync(string key, CancellationToken cancellationToken);

    Task<IReadOnlyList<Setting>> ListAsync(CancellationToken cancellationToken);

    void Add(Setting setting);
}
