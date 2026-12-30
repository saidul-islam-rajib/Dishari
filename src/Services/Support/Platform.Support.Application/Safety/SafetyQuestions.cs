using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Support.Application.Alerts;
using Platform.Support.Application.Contacts;
using Platform.Support.Domain.Alerts;
using Platform.Support.Domain.Safety;

namespace Platform.Support.Application.Safety;

public static class SafetyErrorCodes
{
    public const string Unknown = "safety_question.unknown";
}

public interface ISafetyStore
{
    Task<SafetyQuestion?> FindAsync(SafetyQuestionId id, CancellationToken cancellationToken);

    Task<SafetyQuestion?> FindOpenAsync(Guid accountId, DateTimeOffset since, CancellationToken cancellationToken);

    Task<bool> IsKnownAsync(Guid number, CancellationToken cancellationToken);

    Task<IReadOnlyList<SafetyQuestion>> ListTripAsync(Guid tripId, CancellationToken cancellationToken);

    Task<IReadOnlyList<SafetyQuestionId>> ListSilentAsync(DateTimeOffset before, CancellationToken cancellationToken);

    Task LockAsync(Guid tripId, CancellationToken cancellationToken);

    void Add(SafetyQuestion question);

    Task ForgetAccountAsync(Guid accountId, CancellationToken cancellationToken);
}

public sealed class SafetyRoom(ISafetyStore questions, IAlertStore alerts, IPersonalData personalData, IIdentifierSource identifiers, TimeProvider clock)
{
    public const string FirstLanguage = "en";

    public async Task AskAsync(SafetyCause cause, Guid customerId, Guid riderId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(cause);
        await questions.LockAsync(cause.TripId, cancellationToken);

        if (await questions.IsKnownAsync(cause.Number, cancellationToken))
        {
            return;
        }

        var now = clock.GetUtcNow();
        questions.Add(new SafetyQuestion(new SafetyQuestionId(identifiers.Next()), customerId, true, cause, now));
        questions.Add(new SafetyQuestion(new SafetyQuestionId(identifiers.Next()), riderId, false, cause, now));
    }

    public async Task CloseAsync(Guid tripId, CancellationToken cancellationToken)
    {
        await questions.LockAsync(tripId, cancellationToken);

        foreach (var question in await questions.ListTripAsync(tripId, cancellationToken))
        {
            if (!question.IsClosed)
            {
                question.Close();
            }
        }
    }

    public async Task RaiseAsync(SafetyQuestion question, string language, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(question);

        if (await alerts.FindAsync(new EmergencyAlertId(question.Id.Value), cancellationToken) is null)
        {
            alerts.Add(question.RaiseAlert(personalData.Protect(string.Empty), language, identifiers.Next(), clock.GetUtcNow()));
        }
    }
}

public sealed class SafetySilence(ISafetyStore questions, SafetyRoom room, IUnitOfWork work, ISettings settings, TimeProvider clock)
{
    public async Task LookAsync(CancellationToken cancellationToken)
    {
        var before = clock.GetUtcNow() - (await settings.ReadAsync(cancellationToken)).Seconds(SupportSettings.SafetyAnswerSeconds);

        foreach (var id in await questions.ListSilentAsync(before, cancellationToken))
        {
            await work.ExecuteAsync(token => TellAsync(id, token), keepChangesOnFailure: false, cancellationToken);
        }
    }

    private async Task<Result<Unit>> TellAsync(SafetyQuestionId id, CancellationToken cancellationToken)
    {
        if (await questions.FindAsync(id, cancellationToken) is not { } known)
        {
            return Unit.Value;
        }

        await questions.LockAsync(known.TripId, cancellationToken);

        if ((await questions.ListTripAsync(known.TripId, cancellationToken)).SingleOrDefault(question => question.Id == id) is { IsSettled: false } question)
        {
            question.Settle();
            await room.RaiseAsync(question, SafetyRoom.FirstLanguage, cancellationToken);
        }

        return Unit.Value;
    }
}

public sealed record SafetyQuestionView(Guid Id, Guid TripId, SafetyReason Reason, DateTimeOffset AskedAt, DateTimeOffset AnswerBy);

public sealed record OpenSafetyQuestion(SafetyQuestionView? Question);

public sealed record ReadSafetyQuestion : IQuery<OpenSafetyQuestion>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class ReadSafetyQuestionHandler(ISafetyStore questions, ISettings settings, ICurrentUser user, TimeProvider clock)
    : IRequestHandler<ReadSafetyQuestion, OpenSafetyQuestion>
{
    public async Task<Result<OpenSafetyQuestion>> HandleAsync(ReadSafetyQuestion request, CancellationToken cancellationToken)
    {
        var values = await settings.ReadAsync(cancellationToken);
        var since = clock.GetUtcNow().AddMinutes(-values.WholeNumber(SupportSettings.SafetyShownMinutes));
        return new OpenSafetyQuestion(await questions.FindOpenAsync(user.AccountId!.Value, since, cancellationToken) is { } question
            ? new SafetyQuestionView(
                question.Id.Value,
                question.TripId,
                question.Reason,
                question.AskedAt,
                question.AskedAt + values.Seconds(SupportSettings.SafetyAnswerSeconds))
            : null);
    }
}

public sealed record SeeSafetyQuestion(Guid Id) : ICommand<Unit>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class SeeSafetyQuestionHandler(ISafetyStore questions, IPersonalData personalData, ICurrentUser user, TimeProvider clock)
    : IRequestHandler<SeeSafetyQuestion, Unit>
{
    public async Task<Result<Unit>> HandleAsync(SeeSafetyQuestion request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (await questions.FindAsync(new SafetyQuestionId(request.Id), cancellationToken) is not { } question || question.AccountId != user.AccountId)
        {
            return new Error(SafetyErrorCodes.Unknown, ErrorKind.NotFound);
        }

        question.See(personalData.Protect(user.PhoneNumber ?? string.Empty), clock.GetUtcNow());
        return Unit.Value;
    }
}

public sealed record AnswerSafetyQuestion(Guid Id, SafetyAnswer Answer, string? Language) : ICommand<Unit>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class AnswerSafetyQuestionValidator : AbstractValidator<AnswerSafetyQuestion>
{
    public AnswerSafetyQuestionValidator()
    {
        RuleFor(request => request.Answer).IsInEnum().WithErrorCode(RequestErrorCodes.WrongFormat);
        RuleFor(request => request.Language).HasLanguageForm();
    }
}

public sealed class AnswerSafetyQuestionHandler(
    ISafetyStore questions, SafetyRoom room, IPersonalData personalData, ICurrentUser user, TimeProvider clock)
    : IRequestHandler<AnswerSafetyQuestion, Unit>
{
    public async Task<Result<Unit>> HandleAsync(AnswerSafetyQuestion request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (await questions.FindAsync(new SafetyQuestionId(request.Id), cancellationToken) is not { } question || question.AccountId != user.AccountId)
        {
            return new Error(SafetyErrorCodes.Unknown, ErrorKind.NotFound);
        }

        question.Reply(request.Answer, personalData.Protect(user.PhoneNumber ?? string.Empty), clock.GetUtcNow());

        if (request.Answer == SafetyAnswer.NotOkay)
        {
            await room.RaiseAsync(question, request.Language!, cancellationToken);
        }

        return Unit.Value;
    }
}
