namespace Platform.Settings;

public interface ISettingSource
{
    Task<IReadOnlyDictionary<string, string>> ReadAsync(CancellationToken cancellationToken);
}
