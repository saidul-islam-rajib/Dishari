using Platform.Accounts.Domain.Settings;
using Platform.Application;
using Platform.Domain;

namespace Platform.Accounts.Application.Settings;

public sealed record SettingDeclaration(
    string Key,
    SettingKind Kind,
    string Default,
    SettingAudience Audience,
    IReadOnlyDictionary<string, SettingText> Texts,
    decimal? Minimum = null,
    decimal? Maximum = null,
    int? MaximumLength = null,
    IReadOnlyList<string>? Choices = null)
{
    public Result<SettingDefinition> ToDefinition() => SettingDefinition.Create(
        Key,
        new SettingRules(Kind, Minimum, Maximum, MaximumLength, Choices),
        Default,
        Audience,
        Texts);
}

public sealed class SettingDefiner(ISettingStore settings, ChangeStamps stamps, IUnitOfWork unitOfWork)
{
    public Task<Result<Unit>> DefineAsync(
        string service,
        IReadOnlyList<SettingDeclaration> declarations,
        CancellationToken cancellationToken)
    {
        var definitions = declarations.Select(declaration => declaration.ToDefinition()).ToArray();
        var errors = definitions.SelectMany(definition => definition.Errors).ToArray();

        return errors.Length > 0
            ? Task.FromResult(Result.Failure<Unit>(errors))
            : unitOfWork.ExecuteAsync(
                token => StoreAsync(service, [.. definitions.Select(definition => definition.Value)], token),
                keepChangesOnFailure: false,
                cancellationToken);
    }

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
                errors.AddRange(setting.Redefine(definition, service, stamps.Next()).Errors);
            }
            else
            {
                settings.Add(Setting.Define(definition, service, stamps.Next()));
            }
        }

        return errors.Count > 0 ? Result.Failure<Unit>(errors) : Unit.Value;
    }
}
