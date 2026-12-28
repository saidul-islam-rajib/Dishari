using FluentValidation;
using Platform.Accounts.Application.Access;
using Platform.Accounts.Domain.Settings;
using Platform.Application;
using Platform.Domain;

namespace Platform.Accounts.Application.Settings;

public sealed record ChangeSetting(string Key, string? Value, int Version, string? Reason) : ICommand<SettingView>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ChangeSettings);
}

public sealed class ChangeSettingValidator : AbstractValidator<ChangeSetting>
{
    public ChangeSettingValidator()
    {
        RuleFor(request => request.Reason).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.Reason)
            .MaximumLength(ChangeStamp.MaximumReasonLength)
            .WithErrorCode(RequestErrorCodes.TooLong);
    }
}

public sealed class ChangeSettingHandler(ISettingStore settings, ChangeStamps stamps)
    : IRequestHandler<ChangeSetting, SettingView>
{
    public async Task<Result<SettingView>> HandleAsync(ChangeSetting request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (await settings.FindAsync(request.Key, cancellationToken) is not { } setting)
        {
            return new Error(SettingErrorCodes.Unknown, ErrorKind.NotFound, "key");
        }

        if (setting.Version != request.Version)
        {
            return new Error(RequestErrorCodes.ChangedMeanwhile, ErrorKind.Conflict);
        }

        var changed = setting.Change(request.Value, stamps.Next(request.Reason));
        return changed.Succeeded ? SettingView.From(setting) : Result.Failure<SettingView>(changed.Errors);
    }
}
