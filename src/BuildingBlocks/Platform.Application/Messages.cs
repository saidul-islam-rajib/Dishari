namespace Platform.Application;

public enum MessageChannel
{
    WhatsApp,
    Sms,
    Email,
    Call,
}

public interface IMessageSender
{
    MessageChannel Channel { get; }

    Task SendAsync(string address, string text, CancellationToken cancellationToken);
}

public interface IMessageCarrier
{
    Task<bool> TrySendAsync(
        MessageChannel way, string address, string text, int tries, CancellationToken cancellationToken);
}

public interface IMessageTexts
{
    string Write(string language, string key, params IEnumerable<(string Name, string Value)> values);
}

public interface IBrand
{
    string Name { get; }
}
