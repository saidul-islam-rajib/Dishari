using FluentValidation;
using Platform.Accounts.Application.Access;
using Platform.Application;
using Platform.Domain;

namespace Platform.Accounts.Application.Settings;

public sealed record ChangeSetting(string Key, string? Value, int Version, string? Reason) : ICommand<SettingView>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ChangeSettings);
}

public sealed class ChangeSettingValidator : AbstractValidator<ChangeSetting>
{
    public ChangeSettingValidator() => RuleFor(request => request.Reason).IsReason();
}

public sealed class ChangeSettingHandler(ISettingStore settings, ChangeStamps stamps)
    : IRequestHandler<ChangeSetting, SettingView>
{
    public async Task<Result<SettingView>> HandleAsync(ChangeSetting request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var found = await settings.FindForChangeAsync(request.Key, request.Version, cancellationToken);

        if (!found.Succeeded)
        {
            return Result.Failure<SettingView>(found.Errors);
        }

        var setting = found.Value;
        var changed = setting.Change(request.Value, stamps.Next(request.Reason));
        return changed.Succeeded ? SettingView.From(setting) : Result.Failure<SettingView>(changed.Errors);
    }
}
