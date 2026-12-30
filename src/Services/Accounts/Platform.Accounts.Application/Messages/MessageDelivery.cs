using Platform.Accounts.Domain.Codes;
using Platform.Accounts.Domain.Messages;
using Platform.Application;
using Platform.Domain;

namespace Platform.Accounts.Application.Messages;

public interface ISentMessages
{
    void Add(SentMessage message);

    Task<IReadOnlyList<SentMessage>> ListLatestAsync(
        IReadOnlyCollection<byte[]> contactIndexes, int count, CancellationToken cancellationToken);
}

public sealed class MessageDelivery(
    IEnumerable<IMessageSender> senders,
    ISentMessages sent,
    IPersonalData personalData,
    IIdentifierSource identifiers,
    TimeProvider clock)
{
    public async Task SendAsync(
        MessageKind kind, CodeChannel channel, byte[] contact, string text, CancellationToken cancellationToken)
    {
        var address = personalData.Reveal(contact);
        await senders.Single(sender => sender.Channel == channel.ToMessageChannel())
            .SendAsync(address, text, cancellationToken);
        sent.Add(new SentMessage(
            new SentMessageId(identifiers.Next()), personalData.Index(address), kind, channel, clock.GetUtcNow()));
    }
}
