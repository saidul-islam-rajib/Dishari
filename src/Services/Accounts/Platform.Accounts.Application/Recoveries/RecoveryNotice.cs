using Platform.Accounts.Application.Codes;
using Platform.Accounts.Application.Messages;
using Platform.Accounts.Contracts.Events;
using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Domain.Messages;
using Platform.Accounts.Domain.Recoveries;
using Platform.Application;

namespace Platform.Accounts.Application.Recoveries;

public sealed class AskForRecoveryNotice(IEventPublisher publisher) : IDomainEventHandler<RecoveryRequested>
{
    public Task HandleAsync(RecoveryRequested domainEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        var recovery = domainEvent.RecoveryId.Value;
        return publisher.PublishAsync(new RecoveryNoticeAsked(recovery), recovery.ToString());
    }
}

public sealed class RecoveryNotice(
    IRecoveryStore recoveries,
    ICodeLanguages languages,
    MessageDelivery messages,
    IMessageTexts texts,
    ISettings settings)
{
    public async Task SendAsync(Guid recoveryId, CancellationToken cancellationToken)
    {
        var recovery = await recoveries.FindAsync(new RecoveryId(recoveryId), cancellationToken);
        var open = CodeChannels.FindOpen(await settings.ReadAsync(cancellationToken), ContactKind.Number);
        var channel = CodeChannels.Choose(open, wanted: null);

        if (recovery?.AccountId is null || !channel.Succeeded)
        {
            return;
        }

        var language = await languages.FindLatestAsync(recovery.PhoneId, cancellationToken);
        await messages.SendAsync(
            MessageKind.RecoveryNotice,
            channel.Value,
            recovery.OldNumberContent,
            texts.Write(language, MessageKeys.RecoveryNotice),
            cancellationToken);
    }
}
