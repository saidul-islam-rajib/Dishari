using System.Collections.Concurrent;
using Platform.Accounts.Application.Codes;
using Platform.Accounts.Domain.Codes;

namespace Platform.Accounts.Infrastructure.Messages;

public sealed record PretendMessage(CodeChannel Channel, string Number, string Text, DateTimeOffset SentAt);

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

public abstract class PretendSender(CodeChannel channel, PretendInbox inbox, MessageTexts texts, TimeProvider clock)
    : ICodeSender
{
    public CodeChannel Channel => channel;

    public Task SendAsync(string number, string code, string language, CancellationToken cancellationToken)
    {
        var text = texts.Write(language, MessageTexts.Code, ("code", code));
        inbox.Add(new PretendMessage(channel, number, text, clock.GetUtcNow()));
        return Task.CompletedTask;
    }
}

public sealed class PretendSms(PretendInbox inbox, MessageTexts texts, TimeProvider clock)
    : PretendSender(CodeChannel.Sms, inbox, texts, clock);

public sealed class PretendCall(PretendInbox inbox, MessageTexts texts, TimeProvider clock)
    : PretendSender(CodeChannel.Call, inbox, texts, clock);

public sealed class PretendChat(PretendInbox inbox, MessageTexts texts, TimeProvider clock)
    : PretendSender(CodeChannel.Chat, inbox, texts, clock);
