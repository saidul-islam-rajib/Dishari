using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Rides.Domain.Fines;
using Platform.Rides.Domain.Trips;

namespace Platform.Rides.Application.Fines;

public sealed record ShownQuestion(DateTimeOffset AskedAt, DateTimeOffset AnswerBy, bool? WasRight, string? Answer, DateTimeOffset? AnsweredAt);

public sealed record OwnFine(
    Guid Id, Guid TripId, TripPerson Person, long Paisa, DateTimeOffset GivenAt, FineState State, DateTimeOffset AskUntil, ShownQuestion? Question);

public sealed record OwnCredit(Guid Id, CreditReason Reason, long Paisa, CreditState State, DateTimeOffset GivenAt);

public sealed record OwnFines(IReadOnlyList<OwnFine> Fines, IReadOnlyList<OwnCredit> Credits, DateTimeOffset? PausedUntil);

public sealed record ReadOwnFines : IQuery<OwnFines>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class ReadOwnFinesHandler(IFineStore store, FineDesk desk, ISettings settings, ICurrentUser user)
    : IRequestHandler<ReadOwnFines, OwnFines>
{
    public async Task<Result<OwnFines>> HandleAsync(ReadOwnFines request, CancellationToken cancellationToken)
    {
        var account = user.AccountId!.Value;
        var days = (await settings.ReadAsync(cancellationToken)).WholeNumber(RideSettings.FineQuestionDays);
        return new OwnFines(
            [.. (await store.ListAsync(account, cancellationToken)).Select(fine => FineViews.Show(fine, days))],
            [
                .. (await store.ListCreditsAsync(account, cancellationToken))
                    .Select(credit => new OwnCredit(credit.Id.Value, credit.Reason, credit.Paisa, credit.State, credit.GivenAt)),
            ],
            await desk.FindPauseEndAsync(account, cancellationToken));
    }
}

public sealed record QuestionFine(Guid Id, string? Words) : ICommand<OwnFine>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class QuestionFineValidator : AbstractValidator<QuestionFine>
{
    internal const int LongestWords = 1000;

    public QuestionFineValidator() => RuleFor(request => request.Words).Cascade(CascadeMode.Stop)
        .NotEmpty().WithErrorCode(RequestErrorCodes.Required)
        .MaximumLength(LongestWords).WithErrorCode(RequestErrorCodes.TooLong);
}

public sealed class QuestionFineHandler(
    IFineStore store, IPersonalData personalData, ISettings settings, ICurrentUser user, TimeProvider clock)
    : IRequestHandler<QuestionFine, OwnFine>
{
    public async Task<Result<OwnFine>> HandleAsync(QuestionFine request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var account = user.AccountId!.Value;
        await store.LockAsync(account, cancellationToken);

        if (await store.FindAsync(request.Id, cancellationToken) is not { } fine || fine.AccountId != account)
        {
            return new Error(FineErrorCodes.Unknown, ErrorKind.NotFound, "id");
        }

        var values = await settings.ReadAsync(cancellationToken);
        var days = values.WholeNumber(RideSettings.FineQuestionDays);
        var now = clock.GetUtcNow();
        var asked = fine.Ask(
            personalData.Protect(request.Words!.Trim()), now, fine.GivenAt.AddDays(days), now.AddHours(values.WholeNumber(RideSettings.FineAnswerHours)));
        return asked.Succeeded ? FineViews.Show(fine, days) : Result.Failure<OwnFine>(asked.Errors);
    }
}

internal static class FineViews
{
    public static OwnFine Show(Fine fine, int days) => new(
        fine.Id.Value,
        fine.TripId,
        fine.Person,
        fine.Paisa,
        fine.GivenAt,
        fine.State,
        fine.GivenAt.AddDays(days),
        Show(fine.Question));

    public static ShownQuestion? Show(FineQuestion? question) => question is null
        ? null
        : new ShownQuestion(question.AskedAt, question.AnswerBy, question.WasRight, question.Answer, question.AnsweredAt);
}
