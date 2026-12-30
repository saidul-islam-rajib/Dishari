using FluentValidation;
using Platform.Application;
using Platform.Domain;
using Platform.Support.Application.Contacts;
using Platform.Support.Domain.Alerts;
using Platform.Support.Domain.Contacts;

namespace Platform.Support.Application.Alerts;

public sealed record AlertMessageView(Guid ContactId, string Name, AlertMessageState State);

public sealed record AlertView(
    Guid Id, AlertSource Source, DateTimeOffset RaisedAt, AlertState State, IReadOnlyList<AlertMessageView> Messages, bool IsTeamThere)
{
    internal static AlertView Of(EmergencyAlert alert, IEnumerable<AlertMessage> messages, bool isTeamThere) => new(
        alert.Id.Value,
        alert.Source,
        alert.RaisedAt,
        alert.State,
        [.. messages.OrderBy(message => message.Name, StringComparer.Ordinal)
            .Select(message => new AlertMessageView(message.ContactId.Value, message.Name, message.State))],
        isTeamThere);
}

public sealed record RaiseAlert(
    Guid Id,
    AlertSource Source,
    DateTimeOffset RaisedAt,
    AlertPlace? Place,
    string? Language,
    IReadOnlyList<Guid>? ToldByPhone) : ICommand<AlertView>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class RaiseAlertValidator : AbstractValidator<RaiseAlert>
{
    public const int LongestWords = 300;

    private const double MostLatitude = 90;
    private const double MostLongitude = 180;

    public RaiseAlertValidator()
    {
        RuleFor(request => request.Id).NotEmpty().WithErrorCode(RequestErrorCodes.Required);
        RuleFor(request => request.Source).IsInEnum().NotEqual(AlertSource.Ride).WithErrorCode(RequestErrorCodes.WrongFormat);
        RuleFor(request => request.Language).HasLanguageForm();
        When(request => request.Place is not null, () =>
        {
            RuleFor(request => request.Place!.Latitude)
                .InclusiveBetween(-MostLatitude, MostLatitude).WithErrorCode(RequestErrorCodes.WrongFormat);
            RuleFor(request => request.Place!.Longitude)
                .InclusiveBetween(-MostLongitude, MostLongitude).WithErrorCode(RequestErrorCodes.WrongFormat);
            RuleFor(request => request.Place!.Words)
                .MaximumLength(LongestWords).WithErrorCode(RequestErrorCodes.TooLong);
        });
    }
}

public sealed class RaiseAlertHandler(
    IAlertStore alerts,
    IContactStore contacts,
    DutyRoom room,
    ISettings settings,
    IPersonalData personalData,
    ICurrentUser user,
    IIdentifierSource identifiers,
    TimeProvider clock) : IRequestHandler<RaiseAlert, AlertView>
{
    private static readonly TimeSpan _counted = TimeSpan.FromDays(1);

    public async Task<Result<AlertView>> HandleAsync(RaiseAlert request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var account = user.AccountId!.Value;
        var id = new EmergencyAlertId(request.Id);
        var told = request.ToldByPhone ?? [];
        var now = clock.GetUtcNow();
        var isTeamThere = (await room.ListAsync(cancellationToken)).Count > 0;
        await contacts.LockAsync(account, cancellationToken);

        if (await alerts.FindAsync(id, cancellationToken) is { } known)
        {
            return known.AccountId == account
                ? AlertView.Of(known, await SettleAsync(id, told, now, cancellationToken), isTeamThere)
                : new Error(AlertErrorCodes.Unknown, ErrorKind.NotFound, "id");
        }

        var values = await settings.ReadAsync(cancellationToken);

        if (await alerts.CountAsync(account, now - _counted, cancellationToken) >= values.WholeNumber(SupportSettings.AlertsADay))
        {
            return new Error(AlertErrorCodes.TooMany, ErrorKind.Limited);
        }

        var alert = new EmergencyAlert(
            id,
            account,
            personalData.Protect(user.PhoneNumber ?? string.Empty),
            new AlertCause(request.Source, request.Place, request.Language!, request.RaisedAt.ToUniversalTime()),
            identifiers.Next(),
            now);
        alerts.Add(alert);
        var messages = new List<AlertMessage>();

        foreach (var contact in await contacts.ListAsync(account, cancellationToken))
        {
            if (contact.State != ContactState.Agreed)
            {
                continue;
            }

            var message = new AlertMessage(new AlertMessageId(identifiers.Next()), id, contact);

            if (told.Contains(contact.Id.Value))
            {
                message.Settle(AlertMessageState.ByPhone, now);
            }
            else
            {
                message.Want(identifiers.Next(), now);
            }

            alerts.Add(message);
            messages.Add(message);
        }

        return AlertView.Of(alert, messages, isTeamThere);
    }

    private async Task<IReadOnlyList<AlertMessage>> SettleAsync(
        EmergencyAlertId id, IReadOnlyList<Guid> told, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var messages = await alerts.ListMessagesAsync(id, cancellationToken);

        foreach (var message in messages.Where(message => told.Contains(message.ContactId.Value)))
        {
            message.Settle(AlertMessageState.ByPhone, now);
        }

        return messages;
    }
}

public sealed record ReadOwnAlert(Guid Id) : IQuery<AlertView>
{
    public static AccessRule Access => AccessRule.SignedIn;
}

public sealed class ReadOwnAlertHandler(IAlertStore alerts, DutyRoom room, ICurrentUser user) : IRequestHandler<ReadOwnAlert, AlertView>
{
    public async Task<Result<AlertView>> HandleAsync(ReadOwnAlert request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var id = new EmergencyAlertId(request.Id);
        return await alerts.FindAsync(id, cancellationToken) is { } alert && alert.AccountId == user.AccountId
            ? AlertView.Of(
                alert,
                await alerts.ListMessagesAsync(id, cancellationToken),
                (await room.ListAsync(cancellationToken)).Count > 0)
            : new Error(AlertErrorCodes.Unknown, ErrorKind.NotFound, "id");
    }
}
