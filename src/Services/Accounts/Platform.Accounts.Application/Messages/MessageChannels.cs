using Platform.Accounts.Domain.Codes;
using Platform.Application;

namespace Platform.Accounts.Application.Messages;

internal static class MessageChannels
{
    public static MessageChannel ToMessageChannel(this CodeChannel channel) => Enum.Parse<MessageChannel>(channel.ToString());
}
