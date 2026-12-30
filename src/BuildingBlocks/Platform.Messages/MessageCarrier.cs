using Microsoft.Extensions.Logging;
using Platform.Application;

namespace Platform.Messages;

public sealed partial class MessageCarrier(IEnumerable<IMessageSender> senders, ILogger<MessageCarrier> logger) : IMessageCarrier
{
    public async Task<bool> TrySendAsync(
        MessageChannel way, string address, string text, int tries, CancellationToken cancellationToken)
    {
        var sender = senders.Single(sender => sender.Channel == way);

        for (var left = tries - 1; left >= 0; left--)
        {
            try
            {
                await sender.SendAsync(address, text, cancellationToken);
                return true;
            }
            catch (Exception fault) when (fault is HttpRequestException or TimeoutException or IOException)
            {
                LogNotSent(logger, fault, way, left);
            }
        }

        return false;
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "A message by {Way} was not sent. Tries left: {TriesLeft}")]
    private static partial void LogNotSent(ILogger logger, Exception fault, MessageChannel way, int triesLeft);
}
