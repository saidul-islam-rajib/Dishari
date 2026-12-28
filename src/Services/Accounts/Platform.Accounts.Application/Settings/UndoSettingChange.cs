using FluentValidation;
using Platform.Accounts.Application.Access;
using Platform.Accounts.Domain.Settings;
using Platform.Application;
using Platform.Domain;

namespace Platform.Accounts.Application.Settings;

public sealed record UndoSettingChange(string Key, int Change, int Version, string? Reason) : ICommand<SettingView>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ChangeSettings);
}

public sealed class UndoSettingChangeValidator : AbstractValidator<UndoSettingChange>
{
    public UndoSettingChangeValidator() => RuleFor(request => request.Reason).IsReason();
}

public sealed class UndoSettingChangeHandler(ISettingStore settings, ChangeStamps stamps)
    : IRequestHandler<UndoSettingChange, SettingView>
{
    public async Task<Result<SettingView>> HandleAsync(UndoSettingChange request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var found = await settings.FindForChangeAsync(request.Key, request.Version, cancellationToken);

        if (!found.Succeeded)
        {
            return Result.Failure<SettingView>(found.Errors);
        }

        var setting = found.Value;
        var earlier = request.Change > setting.Version
            ? null
            : await settings.FindChangeAsync(setting.Id, request.Change - 1, cancellationToken);

        if (earlier is null)
        {
            return new Error(SettingErrorCodes.NothingToUndo, ErrorKind.NotFound, "change");
        }

        var undone = setting.Change(earlier.Value, stamps.Next(request.Reason) with { Undoes = request.Change });
        return undone.Succeeded ? SettingView.From(setting) : Result.Failure<SettingView>(undone.Errors);
    }
}
