using FluentValidation;
using Platform.Accounts.Contracts.Events;
using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Domain.Agreements;
using Platform.Application;
using Platform.Domain;

namespace Platform.Accounts.Application.Agreements;

public sealed record GivenAnswer(
    Guid AnswerId,
    string? Key,
    int Version,
    bool Accepted,
    string? Language,
    DateTimeOffset AnsweredAt);

public sealed record GiveAnswers(IReadOnlyList<GivenAnswer>? Answers) : ICommand<Unit>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class GiveAnswersValidator : AbstractValidator<GiveAnswers>
{
    private const int MostAnswers = 100;
    private const int LongestLanguage = 20;

    public GiveAnswersValidator()
    {
        RuleFor(request => request.Answers).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.Answers).Must(answers => answers is null || answers.Count <= MostAnswers)
            .WithErrorCode(RequestErrorCodes.TooLong);
        RuleForEach(request => request.Answers).ChildRules(answer =>
        {
            answer.RuleFor(given => given.AnswerId).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
            answer.RuleFor(given => given.Language).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
            answer.RuleFor(given => given.Language).MaximumLength(LongestLanguage).WithErrorCode(RequestErrorCodes.TooLong);
        });
    }
}

public sealed class GiveAnswersHandler(
    IAgreements agreements,
    IAnswerStore answers,
    IEventPublisher publisher,
    ICurrentUser user,
    TimeProvider clock) : IRequestHandler<GiveAnswers, Unit>
{
    public async Task<Result<Unit>> HandleAsync(GiveAnswers request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        Error[] errors = [.. request.Answers!.Select(Check).OfType<Error>().Distinct()];

        if (errors.Length > 0)
        {
            return Result.Failure<Unit>(errors);
        }

        var accountId = new AccountId(user.AccountId!.Value);
        var known = await answers.ListAsync(accountId, cancellationToken);
        var now = clock.GetUtcNow();
        AgreementAnswer[] added =
        [
            .. request.Answers!
                .DistinctBy(given => given.AnswerId)
                .Where(given => known.All(answer => answer.AnswerId != given.AnswerId))
                .Select(given => new AgreementAnswer
                {
                    AccountId = accountId,
                    AnswerId = given.AnswerId,
                    Key = given.Key!,
                    Version = given.Version,
                    Accepted = given.Accepted,
                    Language = given.Language!,
                    AnsweredAt = given.AnsweredAt < now ? given.AnsweredAt.ToUniversalTime() : now,
                    ReceivedAt = now,
                }),
        ];

        foreach (var answer in added)
        {
            answers.Add(answer);
        }

        await AnnounceAsync(known, [.. known, .. added]);
        return Unit.Value;
    }

    private Error? Check(GivenAnswer given)
    {
        if (agreements.All.SingleOrDefault(agreement => agreement.Key == given.Key) is not { } agreement)
        {
            return new Error(AgreementErrorCodes.Unknown, ErrorKind.Invalid, "answers.key");
        }

        return given.Version >= 1 && given.Version <= agreement.Version
            ? null
            : new Error(AgreementErrorCodes.UnknownVersion, ErrorKind.Invalid, "answers.version");
    }

    private async Task AnnounceAsync(IReadOnlyList<AgreementAnswer> before, IReadOnlyList<AgreementAnswer> after)
    {
        foreach (var agreement in agreements.All)
        {
            var latest = AgreementAnswer.FindLatest(after, agreement.Key);

            if (latest is null || latest == AgreementAnswer.FindLatest(before, agreement.Key))
            {
                continue;
            }

            var account = latest.AccountId.Value;
            await publisher.PublishAsync(
                new ConsentChanged(account, agreement.Key, latest.Version, agreement.IsAcceptedBy(latest), latest.AnsweredAt),
                account.ToString());
        }
    }
}
