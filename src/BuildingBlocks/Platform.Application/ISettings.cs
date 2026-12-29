using System.Globalization;

namespace Platform.Application;

public interface ISettings
{
    Task<SettingValues> ReadAsync(CancellationToken cancellationToken);
}

public sealed class SettingValues(IReadOnlyDictionary<string, string> values)
{
    public string Text(string key) => values.TryGetValue(key, out var value)
        ? value
        : throw new KeyNotFoundException($"The setting {key} is not declared.");

    public TChoice Choice<TChoice>(string key)
        where TChoice : struct, Enum => Enum.Parse<TChoice>(Text(key));

    public bool Switch(string key) => bool.Parse(Text(key));

    public int WholeNumber(string key) => int.Parse(Text(key), CultureInfo.InvariantCulture);

    public decimal Number(string key) => decimal.Parse(Text(key), CultureInfo.InvariantCulture);

    public IReadOnlyList<string> List(string key) =>
        Text(key).Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

    public TimeSpan Seconds(string key) => TimeSpan.FromSeconds(WholeNumber(key));
}
