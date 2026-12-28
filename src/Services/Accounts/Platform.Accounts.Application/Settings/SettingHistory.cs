using FluentValidation;
using Platform.Accounts.Application.Access;
using Platform.Accounts.Application.Accounts;
using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Domain.Settings;
using Platform.Application;
using Platform.Domain;

namespace Platform.Accounts.Application.Settings;

public sealed record SettingChangeView(
    int Version,
    string Value,
    DateTimeOffset ChangedAt,
    Guid? ChangedBy,
    string? ChangedByName,
    string? Reason,
    int? Undoes);

public sealed record ReadSettingHistory(string Key, int? Before, int? Size) : IQuery<Page<SettingChangeView>>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.ViewSettings);
}

public sealed class ReadSettingHistoryValidator : AbstractValidator<ReadSettingHistory>
{
    public ReadSettingHistoryValidator() => RuleFor(request => request.Size).IsPageSize();
}

public sealed class ReadSettingHistoryHandler(ISettingStore settings, IAccountStore accounts)
    : IRequestHandler<ReadSettingHistory, Page<SettingChangeView>>
{
    public async Task<Result<Page<SettingChangeView>>> HandleAsync(
        ReadSettingHistory request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (await settings.FindAsync(request.Key, cancellationToken) is not { } setting)
        {
            return new Error(SettingErrorCodes.Unknown, ErrorKind.NotFound, "key");
        }

        var size = request.Size ?? PageSize.Default;
        var changes = await settings.ListChangesAsync(
            setting.Id, request.Before ?? int.MaxValue, size + 1, cancellationToken);

        var names = await accounts.ReadNamesAsync(
            [.. changes.Select(change => change.ChangedBy).OfType<Guid>().Distinct().Select(id => new AccountId(id))],
            cancellationToken);

        return changes
            .Select(change => new SettingChangeView(
                change.Version,
                change.Value,
                change.ChangedAt,
                change.ChangedBy,
                change.ChangedBy is { } by ? names.GetValueOrDefault(new AccountId(by)) : null,
                change.Reason,
                change.Undoes))
            .ToPage(size);
    }
}

public sealed class KeepSettingChange(ISettingStore settings) : IDomainEventHandler<SettingChanged>
{
    public Task HandleAsync(SettingChanged domainEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        settings.Add(new SettingChange(
            domainEvent.Setting.Id, domainEvent.Version, domainEvent.Value, domainEvent.Stamp));
        return Task.CompletedTask;
    }
}
