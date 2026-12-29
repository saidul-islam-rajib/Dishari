using Platform.Accounts.Application.Access;
using Platform.Application;
using Platform.Domain;

namespace Platform.Accounts.Application.Settings;

public sealed record ListSettings : IQuery<IReadOnlyList<SettingView>>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ViewSettings);
}

public sealed class ListSettingsHandler(ISettingStore settings) : IRequestHandler<ListSettings, IReadOnlyList<SettingView>>
{
    public async Task<Result<IReadOnlyList<SettingView>>> HandleAsync(
        ListSettings request,
        CancellationToken cancellationToken)
    {
        var all = await settings.ListAsync(cancellationToken);
        return Result.Success<IReadOnlyList<SettingView>>([.. all.Select(SettingView.From)]);
    }
}
