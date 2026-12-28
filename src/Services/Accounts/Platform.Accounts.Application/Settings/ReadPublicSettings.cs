using Platform.Accounts.Domain.Settings;
using Platform.Application;
using Platform.Domain;

namespace Platform.Accounts.Application.Settings;

public sealed record ReadPublicSettings : IQuery<IReadOnlyDictionary<string, string>>
{
    public static AccessRule Access => AccessRule.Anyone;
}

public sealed class ReadPublicSettingsHandler(ISettingStore settings)
    : IRequestHandler<ReadPublicSettings, IReadOnlyDictionary<string, string>>
{
    public async Task<Result<IReadOnlyDictionary<string, string>>> HandleAsync(
        ReadPublicSettings request,
        CancellationToken cancellationToken)
    {
        var all = await settings.ListAsync(cancellationToken);

        return Result.Success<IReadOnlyDictionary<string, string>>(all
            .Where(setting => setting.Audience == SettingAudience.Everyone)
            .ToDictionary(setting => setting.Key, setting => setting.Value));
    }
}
