using Platform.Accounts.Domain.Settings;
using Platform.AccountsDecisions.Contracts.Events;
using Platform.Application;
using Platform.Domain;
using Platform.Settings.Contracts;

namespace Platform.Accounts.Application.Settings;

public sealed class SettingDefiner(ISettingStore settings, ChangeStamps stamps, IUnitOfWork unitOfWork, IEventPublisher publisher)
{
    public const string KeyDetail = "key";

    public static Result<SettingDefinition> ToDefinition(DeclaredSetting declared)
    {
        ArgumentNullException.ThrowIfNull(declared);
        var definition = SettingDefinition.Create(
            declared.Key,
            new SettingRules(
                Enum.Parse<SettingKind>(declared.Kind.ToString()),
                declared.Minimum,
                declared.Maximum,
                declared.MaximumLength,
                declared.Choices,
                declared.MayBeEmpty),
            declared.Default,
            Enum.Parse<SettingAudience>(declared.Audience.ToString()),
            declared.Texts.ToDictionary(text => text.Key, text => new SettingText(text.Value.Name, text.Value.Help)));

        return definition.Succeeded ? definition : Result.Failure<SettingDefinition>(Name(definition.Errors, declared.Key));
    }

    public Task<Result<Unit>> DefineAsync(
        string service,
        IReadOnlyList<DeclaredSetting> declared,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(declared);
        var definitions = declared.Select(ToDefinition).ToArray();
        var errors = definitions.SelectMany(definition => definition.Errors).ToArray();

        return errors.Length > 0
            ? Task.FromResult(Result.Failure<Unit>(errors))
            : unitOfWork.ExecuteAsync(
                token => StoreAsync(service, [.. definitions.Select(definition => definition.Value)], token),
                keepChangesOnFailure: false,
                cancellationToken);
    }

    private static Error[] Name(IReadOnlyList<Error> errors, string key) =>
    [
        .. errors.Select(error => new Error(
            error.Code,
            error.Kind,
            error.Field,
            new Dictionary<string, object>(error.Details) { [KeyDetail] = key })),
    ];

    private async Task<Result<Unit>> StoreAsync(
        string service,
        IReadOnlyList<SettingDefinition> definitions,
        CancellationToken cancellationToken)
    {
        var errors = new List<Error>();

        foreach (var definition in definitions)
        {
            if (await settings.FindAsync(definition.Key.Value, cancellationToken) is { } setting)
            {
                errors.AddRange(Name(setting.Redefine(definition, service, stamps.Next()).Errors, setting.Key));
                await publisher.PublishAsync(
                    new SettingValueChanged(setting.Service, setting.Key, setting.Value, setting.Version), setting.Key);
            }
            else
            {
                settings.Add(Setting.Define(definition, service, stamps.Next()));
            }
        }

        return errors.Count > 0 ? Result.Failure<Unit>(errors) : Unit.Value;
    }
}
