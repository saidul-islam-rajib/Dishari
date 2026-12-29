using Platform.Accounts.Domain.Settings;
using Platform.Application;
using Platform.Domain;

namespace Platform.Accounts.Application.Settings;

public interface ISettingRule
{
    IReadOnlyList<string> Keys { get; }

    Result<Unit> Check(SettingValues values);
}

public sealed class SettingGuard(IEnumerable<ISettingRule> rules, ISettingStore settings)
{
    public async Task<Result<Setting>> FindAsync(string key, int version, CancellationToken cancellationToken)
    {
        string[] together = [.. FindRules(key).SelectMany(rule => rule.Keys).Distinct()];

        if (together.Length > 0)
        {
            await settings.LockAsync(together, cancellationToken);
        }

        return await settings.FindForChangeAsync(key, version, cancellationToken);
    }

    public async Task<Result<SettingView>> AcceptAsync(Setting changed, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(changed);
        var concerned = FindRules(changed.Key).ToArray();

        if (concerned.Length == 0)
        {
            return SettingView.From(changed);
        }

        var values = new Dictionary<string, string>(await settings.ReadValuesAsync(cancellationToken))
        {
            [changed.Key] = changed.Value,
        };
        var after = new SettingValues(values);
        Error[] errors = [.. concerned.SelectMany(rule => rule.Check(after).Errors)];
        return errors.Length == 0 ? SettingView.From(changed) : Result.Failure<SettingView>(errors);
    }

    private IEnumerable<ISettingRule> FindRules(string key) => rules.Where(rule => rule.Keys.Contains(key));
}
