using Platform.Application;
using Platform.Domain;
using Platform.Support.Application.Contacts;
using Platform.Support.Contracts.Events;
using Platform.Support.Domain.Alerts;

namespace Platform.Support.Application.Alerts;

public sealed class AlertWarnings(
    IAlertStore alerts,
    DutyRoom room,
    IUnitOfWork work,
    IEventPublisher publisher,
    ISettings settings,
    IIdentifierSource identifiers,
    TimeProvider clock)
{
    public async Task WarnAsync(CancellationToken cancellationToken)
    {
        var members = await room.ListAsync(cancellationToken);

        if (members.Count == 0)
        {
            return;
        }

        var values = await settings.ReadAsync(cancellationToken);
        var before = clock.GetUtcNow().AddMinutes(-values.WholeNumber(SupportSettings.TakeMinutes));
        var most = values.WholeNumber(SupportSettings.MostWarnings);

        foreach (var id in await alerts.ListUnansweredAsync(before, most, cancellationToken))
        {
            await work.ExecuteAsync(token => WarnAsync(id, members, before, token), keepChangesOnFailure: false, cancellationToken);
        }
    }

    private async Task<Result<Unit>> WarnAsync(
        EmergencyAlertId id, IReadOnlyList<DutyMember> members, DateTimeOffset before, CancellationToken cancellationToken)
    {
        await alerts.LockAsync(id, cancellationToken);
        var alert = await alerts.FindAsync(id, cancellationToken);

        if (alert is not { State: AlertState.Open, TakenBy: null } || (alert.WarnedAt ?? alert.ReceivedAt) > before)
        {
            return Unit.Value;
        }

        var now = clock.GetUtcNow();
        alert.WarnAgain(now);
        alerts.Add(new AlertStep(new AlertStepId(identifiers.Next()), id, AlertStepKind.WarnedAgain, null, now));

        foreach (var member in members.Where(member => member.NumberContent is not null))
        {
            await publisher.PublishAsync(new DutyWarningAsked(id.Value, member.Id.Value), member.Id.Value.ToString());
        }

        return Unit.Value;
    }
}

public sealed class DutyMessages(
    IAlertStore alerts,
    IDutyStore duty,
    IMessageCarrier carrier,
    IMessageTexts texts,
    IPersonalData personalData,
    ISettings settings)
{
    public async Task SendAsync(Guid alertId, Guid memberId, CancellationToken cancellationToken)
    {
        var alert = await alerts.FindAsync(new EmergencyAlertId(alertId), cancellationToken);
        var member = await duty.FindAsync(new DutyMemberId(memberId), cancellationToken);

        if (alert is not { State: AlertState.Open, TakenBy: null } || member?.NumberContent is not { } number)
        {
            return;
        }

        var values = await settings.ReadAsync(cancellationToken);
        await carrier.TrySendAsync(
            values.Choice<MessageChannel>(SupportSettings.DutyMessageWay),
            personalData.Reveal(number),
            texts.Write(member.Language, alert.IsPractice ? MessageKeys.PracticeWarning : MessageKeys.DutyWarning),
            values.WholeNumber(SupportSettings.AlertMessageTries),
            cancellationToken);
    }
}
