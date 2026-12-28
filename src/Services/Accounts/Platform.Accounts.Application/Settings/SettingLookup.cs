using Platform.Accounts.Domain.Settings;
using Platform.Application;
using Platform.Domain;

namespace Platform.Accounts.Application.Settings;

internal static class SettingLookup
{
    public static async Task<Result<Setting>> FindForChangeAsync(
        this ISettingStore settings,
        string key,
        int version,
        CancellationToken cancellationToken) =>
        await settings.FindAsync(key, cancellationToken) switch
        {
            null => new Error(SettingErrorCodes.Unknown, ErrorKind.NotFound, "key"),
            var setting when setting.Version != version =>
                new Error(RequestErrorCodes.ChangedMeanwhile, ErrorKind.Conflict),
            var setting => setting,
        };
}
