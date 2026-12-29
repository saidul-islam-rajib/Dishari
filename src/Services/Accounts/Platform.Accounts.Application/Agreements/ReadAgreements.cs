using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Domain.Agreements;
using Platform.Application;
using Platform.Domain;

namespace Platform.Accounts.Application.Agreements;

public sealed record AgreementView(
    string Key,
    AgreementKind Kind,
    int Version,
    IReadOnlyList<string> Types,
    string? Permission,
    string Title,
    string Body);

public sealed record ReadAgreements(string? Language) : IQuery<IReadOnlyList<AgreementView>>
{
    public static AccessRule Access => AccessRule.Anyone;
}

public sealed class ReadAgreementsHandler(IAgreements agreements)
    : IRequestHandler<ReadAgreements, IReadOnlyList<AgreementView>>
{
    public Task<Result<IReadOnlyList<AgreementView>>> HandleAsync(
        ReadAgreements request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        IReadOnlyList<AgreementView> views =
        [
            .. from agreement in agreements.All
               let text = agreements.Read(agreement.Key, request.Language)
               select new AgreementView(
                   agreement.Key, agreement.Kind, agreement.Version, agreement.Types, agreement.Permission,
                   text.Title, text.Body),
        ];
        return Task.FromResult(Result.Success(views));
    }
}

public sealed record OwnAnswer(
    string Key,
    AgreementKind Kind,
    int CurrentVersion,
    int? AnsweredVersion,
    bool Accepted,
    bool NeedsAnswer,
    DateTimeOffset? AnsweredAt);

public sealed record ReadOwnAnswers : IQuery<IReadOnlyList<OwnAnswer>>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class ReadOwnAnswersHandler(IAgreements agreements, IAnswerStore answers, ICurrentUser user)
    : IRequestHandler<ReadOwnAnswers, IReadOnlyList<OwnAnswer>>
{
    public async Task<Result<IReadOnlyList<OwnAnswer>>> HandleAsync(
        ReadOwnAnswers request,
        CancellationToken cancellationToken)
    {
        var given = await answers.ListAsync(new AccountId(user.AccountId!.Value), cancellationToken);
        IReadOnlyList<OwnAnswer> own =
        [
            .. from agreement in agreements.All
               let latest = AgreementAnswer.FindLatest(given, agreement.Key)
               select new OwnAnswer(
                   agreement.Key,
                   agreement.Kind,
                   agreement.Version,
                   latest?.Version,
                   agreement.IsAcceptedBy(latest),
                   latest?.Version != agreement.Version,
                   latest?.AnsweredAt),
        ];
        return Result.Success(own);
    }
}
