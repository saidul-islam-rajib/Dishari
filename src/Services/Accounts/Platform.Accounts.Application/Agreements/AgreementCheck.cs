using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Domain.Agreements;
using Platform.Domain;

namespace Platform.Accounts.Application.Agreements;

public enum AgreementKind
{
    Notice,
    Terms,
    Consent,
}

public sealed record Agreement(
    string Key,
    AgreementKind Kind,
    int Version,
    IReadOnlyList<string> Types,
    string? Permission = null)
{
    public bool IsAcceptedBy(AgreementAnswer? answer) => answer is { Accepted: true } && answer.Version == Version;

    public bool IsNeededFor(string type) =>
        Kind != AgreementKind.Consent && Permission is null && (Types.Count == 0 || Types.Contains(type));
}

public sealed record AgreementText(string Title, string Body);

public interface IAgreements
{
    IReadOnlyList<Agreement> All { get; }

    AgreementText Read(string key, string? language);
}

public interface IAnswerStore
{
    Task<IReadOnlyList<AgreementAnswer>> ListAsync(AccountId accountId, CancellationToken cancellationToken);

    void Add(AgreementAnswer answer);
}

public sealed class AgreementCheck(IAgreements agreements, IAnswerStore answers)
{
    public async Task<Result<Unit>> CheckAsync(AccountId accountId, string type, CancellationToken cancellationToken)
    {
        var given = await answers.ListAsync(accountId, cancellationToken);
        string[] missing =
        [
            .. agreements.All
                .Where(agreement => agreement.IsNeededFor(type)
                    && !agreement.IsAcceptedBy(AgreementAnswer.FindLatest(given, agreement.Key)))
                .Select(agreement => agreement.Key),
        ];

        return missing.Length == 0
            ? Unit.Value
            : new Error(
                AgreementErrorCodes.Needed,
                ErrorKind.Conflict,
                details: new Dictionary<string, object> { ["agreements"] = missing });
    }
}
