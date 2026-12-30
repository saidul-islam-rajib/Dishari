using System.Collections.Concurrent;
using Platform.Application;

namespace Platform.Messages;

public sealed record PretendMessage(MessageChannel Channel, string Address, string Text, DateTimeOffset SentAt);

public sealed class PretendInbox(MessageOptions options)
{
    private readonly ConcurrentQueue<PretendMessage> _messages = new();

    public IReadOnlyList<PretendMessage> Messages => [.. _messages];

    public void Add(PretendMessage message)
    {
        _messages.Enqueue(message);

        while (_messages.Count > options.PretendInboxSize)
        {
            _messages.TryDequeue(out _);
        }
    }
}

public abstract class PretendSender(MessageChannel channel, PretendInbox inbox, TimeProvider clock)
    : IMessageSender
{
    public MessageChannel Channel => channel;

    public Task SendAsync(string address, string text, CancellationToken cancellationToken)
    {
        inbox.Add(new PretendMessage(channel, address, text, clock.GetUtcNow()));
        return Task.CompletedTask;
    }
}

public sealed class PretendSms(PretendInbox inbox, TimeProvider clock)
    : PretendSender(MessageChannel.Sms, inbox, clock);

public sealed class PretendCall(PretendInbox inbox, TimeProvider clock)
    : PretendSender(MessageChannel.Call, inbox, clock);

public sealed class PretendWhatsApp(PretendInbox inbox, TimeProvider clock)
    : PretendSender(MessageChannel.WhatsApp, inbox, clock);

public sealed class PretendEmail(PretendInbox inbox, TimeProvider clock)
    : PretendSender(MessageChannel.Email, inbox, clock);
