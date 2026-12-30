using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Support.Application.Access;
using Platform.Support.Application.Contacts;
using Platform.Support.Application.Safety;
using Platform.Support.Domain.Alerts;
using Platform.Support.Domain.Contacts;
using Platform.Support.Domain.Safety;

namespace Platform.Support.Application.Alerts;

public sealed record AlertRow(
    Guid Id,
    AlertSource Source,
    bool IsPractice,
    AlertState State,
    DateTimeOffset RaisedAt,
    DateTimeOffset ReceivedAt,
    string? Place,
    Guid? TakenBy,
    int Warnings,
    DateTimeOffset? ClosedAt,
    AlertResult? Result)
{
    internal static AlertRow Of(EmergencyAlert alert) => new(
        alert.Id.Value,
        alert.Source,
        alert.IsPractice,
        alert.State,
        alert.RaisedAt,
        alert.ReceivedAt,
        alert.Place?.Words,
        alert.TakenBy,
        alert.Warnings,
        alert.ClosedAt,
        alert.Result);
}

public sealed record AlertStepView(AlertStepKind Kind, DateTimeOffset At, Guid? By, string? Contact);

public sealed record AlertContactView(Guid Id, string Name, AlertMessageState State, string? Number);

public sealed record AlertForTeam(
    AlertRow Alert,
    AlertPlace? Place,
    string? MapLink,
    string? Number,
    string EmergencyNumber,
    IReadOnlyList<AlertContactView> Contacts,
    IReadOnlyList<AlertStepView> Steps,
    string? Note,
    SafetyView? Question);

public sealed record SafetyView(SafetyReason Reason, bool IsCustomer, DateTimeOffset AskedAt, DateTimeOffset? SeenAt, SafetyAnswer? Answer, DateTimeOffset? AnsweredAt);

public sealed class AlertDesk(
    IAlertStore alerts,
    ISafetyStore questions,
    IPersonalData personalData,
    ISettings settings,
    ICurrentUser user,
    IIdentifierSource identifiers,
    TimeProvider clock)
{
    public Guid MemberId => user.AccountId!.Value;

    public async Task<Result<EmergencyAlert>> FindAsync(Guid id, CancellationToken cancellationToken)
    {
        var alertId = new EmergencyAlertId(id);
        await alerts.LockAsync(alertId, cancellationToken);
        return await alerts.FindAsync(alertId, cancellationToken) is { } alert
            ? alert
            : new Error(AlertErrorCodes.Unknown, ErrorKind.NotFound, "id");
    }

    public async Task<Result<EmergencyAlert>> FindOwnAsync(Guid id, CancellationToken cancellationToken)
    {
        var found = await FindAsync(id, cancellationToken);

        if (!found.Succeeded)
        {
            return found;
        }

        var turn = found.Value.CheckTurn(MemberId);
        return turn.Succeeded ? found : Result.Failure<EmergencyAlert>(turn.Errors);
    }

    public AlertStep Note(EmergencyAlert alert, AlertStepKind kind, EmergencyContactId? contact = null)
    {
        ArgumentNullException.ThrowIfNull(alert);
        var step = new AlertStep(new AlertStepId(identifiers.Next()), alert.Id, kind, MemberId, clock.GetUtcNow(), contact);
        alerts.Add(step);
        return step;
    }

    public async Task<AlertForTeam> ShowAsync(
        EmergencyAlert alert, CancellationToken cancellationToken, AlertStep? added = null)
    {
        ArgumentNullException.ThrowIfNull(alert);
        var isOwn = alert.CheckTurn(MemberId).Succeeded;
        var values = await settings.ReadAsync(cancellationToken);
        var messages = await alerts.ListMessagesAsync(alert.Id, cancellationToken);
        var steps = await alerts.ListStepsAsync(alert.Id, cancellationToken);
        var number = isOwn ? personalData.Reveal(alert.NumberContent) : null;

        return new AlertForTeam(
            AlertRow.Of(alert),
            alert.Place,
            alert.Place?.LinkTo(values),
            string.IsNullOrEmpty(number) ? null : number,
            values.Text(SupportSettings.EmergencyNumber),
            [.. messages.OrderBy(message => message.Name, StringComparer.Ordinal).Select(message => new AlertContactView(
                message.ContactId.Value,
                message.Name,
                message.State,
                isOwn ? personalData.Reveal(message.NumberContent) : null))],
            [.. steps.Concat(added is null ? [] : [added]).OrderBy(step => step.At).ThenBy(step => step.Id.Value)
                .Select(step => new AlertStepView(
                    step.Kind,
                    step.At,
                    step.By,
                    messages.FirstOrDefault(message => message.ContactId == step.ContactId)?.Name))],
            alert.NoteContent is { } note ? personalData.Reveal(note) : null,
            alert.Source == AlertSource.Ride && await questions.FindAsync(new SafetyQuestionId(alert.Id.Value), cancellationToken) is { } question
                ? new SafetyView(question.Reason, question.IsCustomer, question.AskedAt, question.SeenAt, question.Answer, question.AnsweredAt)
                : null);
    }
}

public sealed record ListAlerts : IQuery<IReadOnlyList<AlertRow>>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.AnswerAlerts);
}

public sealed class ListAlertsHandler(IAlertStore alerts, ISettings settings) : IRequestHandler<ListAlerts, IReadOnlyList<AlertRow>>
{
    public async Task<Result<IReadOnlyList<AlertRow>>> HandleAsync(ListAlerts request, CancellationToken cancellationToken)
    {
        var most = (await settings.ReadAsync(cancellationToken)).WholeNumber(SupportSettings.AlertsShown);
        return Result.Success<IReadOnlyList<AlertRow>>([.. (await alerts.ListAsync(most, cancellationToken)).Select(AlertRow.Of)]);
    }
}

public sealed record ReadAlert(Guid Id) : IQuery<AlertForTeam>
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.AnswerAlerts);
}

public sealed class ReadAlertHandler(IAlertStore alerts, AlertDesk desk) : IRequestHandler<ReadAlert, AlertForTeam>
{
    public async Task<Result<AlertForTeam>> HandleAsync(ReadAlert request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return await alerts.FindAsync(new EmergencyAlertId(request.Id), cancellationToken) is { } alert
            ? await desk.ShowAsync(alert, cancellationToken)
            : new Error(AlertErrorCodes.Unknown, ErrorKind.NotFound, "id");
    }
}

public sealed record TakeAlert(Guid Id, bool TakesOver) : ICommand<AlertForTeam>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.AnswerAlerts);

    public AuditSubject Audit => new("emergency_alerts.take", Id.ToString(), null) { NeedsReason = false };
}

public sealed class TakeAlertHandler(AlertDesk desk, TimeProvider clock) : IRequestHandler<TakeAlert, AlertForTeam>
{
    public async Task<Result<AlertForTeam>> HandleAsync(TakeAlert request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var found = await desk.FindAsync(request.Id, cancellationToken);

        if (!found.Succeeded)
        {
            return Result.Failure<AlertForTeam>(found.Errors);
        }

        var isOwn = found.Value.TakenBy == desk.MemberId;
        var taken = found.Value.Take(desk.MemberId, request.TakesOver, clock.GetUtcNow());

        if (!taken.Succeeded)
        {
            return Result.Failure<AlertForTeam>(taken.Errors);
        }

        var step = isOwn ? null : desk.Note(found.Value, taken.Value);
        return await desk.ShowAsync(found.Value, cancellationToken, step);
    }
}

public sealed record NoteAlertCall(Guid Id, AlertStepKind Kind, Guid? ContactId) : ICommand<AlertForTeam>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.AnswerAlerts);

    public AuditSubject Audit => new("emergency_alerts.call", Id.ToString(), null) { NeedsReason = false };
}

public sealed class NoteAlertCallValidator : AbstractValidator<NoteAlertCall>
{
    private static readonly AlertStepKind[] _calls =
        [AlertStepKind.CalledRider, AlertStepKind.CalledContact, AlertStepKind.CalledEmergency];

    public NoteAlertCallValidator()
    {
        RuleFor(request => request.Kind).Must(_calls.Contains).WithErrorCode(RequestErrorCodes.WrongFormat);
        RuleFor(request => request.ContactId).NotNull()
            .When(request => request.Kind == AlertStepKind.CalledContact).WithErrorCode(RequestErrorCodes.Required);
    }
}

public sealed class NoteAlertCallHandler(IAlertStore alerts, AlertDesk desk) : IRequestHandler<NoteAlertCall, AlertForTeam>
{
    public async Task<Result<AlertForTeam>> HandleAsync(NoteAlertCall request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var found = await desk.FindOwnAsync(request.Id, cancellationToken);

        if (!found.Succeeded)
        {
            return Result.Failure<AlertForTeam>(found.Errors);
        }

        EmergencyContactId? contact = request.Kind == AlertStepKind.CalledContact
            ? new EmergencyContactId(request.ContactId!.Value)
            : null;
        var messages = await alerts.ListMessagesAsync(found.Value.Id, cancellationToken);

        if (contact is not null && messages.All(message => message.ContactId != contact))
        {
            return new Error(AlertErrorCodes.UnknownContact, ErrorKind.NotFound, "contactId");
        }

        return await desk.ShowAsync(found.Value, cancellationToken, desk.Note(found.Value, request.Kind, contact));
    }
}

public sealed record CloseAlert(Guid Id, AlertResult Result, string? Note) : ICommand<AlertForTeam>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.AnswerAlerts);

    public AuditSubject Audit => new("emergency_alerts.close", Id.ToString(), null) { NeedsReason = false };
}

public sealed class CloseAlertValidator : AbstractValidator<CloseAlert>
{
    public const int LongestNote = 1000;

    public CloseAlertValidator()
    {
        RuleFor(request => request.Result).IsInEnum().WithErrorCode(RequestErrorCodes.WrongFormat);
        RuleFor(request => request.Note).MaximumLength(LongestNote).WithErrorCode(RequestErrorCodes.TooLong);
    }
}

public sealed class CloseAlertHandler(AlertDesk desk, IPersonalData personalData, TimeProvider clock)
    : IRequestHandler<CloseAlert, AlertForTeam>
{
    public async Task<Result<AlertForTeam>> HandleAsync(CloseAlert request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var found = await desk.FindOwnAsync(request.Id, cancellationToken);

        if (!found.Succeeded)
        {
            return Result.Failure<AlertForTeam>(found.Errors);
        }

        var note = string.IsNullOrWhiteSpace(request.Note) ? null : personalData.Protect(request.Note.Trim());
        found.Value.Close(request.Result, note, clock.GetUtcNow());
        return await desk.ShowAsync(found.Value, cancellationToken, desk.Note(found.Value, AlertStepKind.Closed));
    }
}

public sealed record StartPractice(Guid Id, string? Language) : ICommand<Unit>, IAudited
{
    public static AccessRule Access { get; } = AccessRule.WithPermission(Permissions.AnswerAlerts);

    public AuditSubject Audit => new("emergency_alerts.practice", Id.ToString(), null) { NeedsReason = false };
}

public sealed class StartPracticeValidator : AbstractValidator<StartPractice>
{
    public StartPracticeValidator()
    {
        RuleFor(request => request.Id).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.Language).HasLanguageForm();
    }
}

public sealed class StartPracticeHandler(
    IAlertStore alerts,
    IPersonalData personalData,
    ICurrentUser user,
    IIdentifierSource identifiers,
    TimeProvider clock) : IRequestHandler<StartPractice, Unit>
{
    public async Task<Result<Unit>> HandleAsync(StartPractice request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var id = new EmergencyAlertId(request.Id);
        await alerts.LockAsync(id, cancellationToken);

        if (await alerts.FindAsync(id, cancellationToken) is null)
        {
            var now = clock.GetUtcNow();
            alerts.Add(new EmergencyAlert(
                id,
                user.AccountId!.Value,
                personalData.Protect(user.PhoneNumber ?? string.Empty),
                new AlertCause(AlertSource.Button, null, request.Language!, now) { IsPractice = true },
                identifiers.Next(),
                now));
        }

        return Unit.Value;
    }
}
