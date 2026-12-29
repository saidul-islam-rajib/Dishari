using Platform.Accounts.Domain.Codes;

namespace Platform.Accounts.Application.Messages;

public interface IMessageSender
{
    CodeChannel Channel { get; }

    Task SendAsync(string address, string text, CancellationToken cancellationToken);
}

public interface IMessageTexts
{
    string Write(string language, string key, params IEnumerable<(string Name, string Value)> values);
}

public interface IBrand
{
    string Name { get; }
}

public static class MessageKeys
{
    public const string Code = "message.code";
    public const string GuardianCode = "message.guardian_code";
    public const string RecoveryNotice = "message.recovery_notice";
}
