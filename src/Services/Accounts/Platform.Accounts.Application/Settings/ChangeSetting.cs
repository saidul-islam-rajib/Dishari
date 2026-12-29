using Platform.Accounts.Application.Access;
using Platform.Application;
using Platform.Domain;

namespace Platform.Accounts.Application.Settings;

public sealed record ChangeSetting(string Key, string? Value, int Version, string? Reason) : ICommand<SettingView>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ChangeSettings);

    public AuditSubject Audit => new("settings.change", Key, Reason);
}

public sealed class ChangeSettingHandler(SettingGuard guard, ChangeStamps stamps)
    : IRequestHandler<ChangeSetting, SettingView>
{
    public async Task<Result<SettingView>> HandleAsync(ChangeSetting request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var found = await guard.FindAsync(request.Key, request.Version, cancellationToken);

        if (!found.Succeeded)
        {
            return Result.Failure<SettingView>(found.Errors);
        }

        var setting = found.Value;
        var changed = setting.Change(request.Value, stamps.Next(request.Reason));
        return changed.Succeeded
            ? await guard.AcceptAsync(setting, cancellationToken)
            : Result.Failure<SettingView>(changed.Errors);
    }
}
