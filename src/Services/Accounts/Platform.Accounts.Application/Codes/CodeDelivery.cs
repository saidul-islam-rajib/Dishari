using Platform.Accounts.Application.Messages;
using Platform.Accounts.Contracts.Events;
using Platform.Accounts.Domain.Codes;
using Platform.Accounts.Domain.Messages;
using Platform.Accounts.Domain.Phones;
using Platform.Application;

namespace Platform.Accounts.Application.Codes;

public interface ICodeLanguages
{
    Task<string> FindLatestAsync(PhoneId phoneId, CancellationToken cancellationToken);
}

public sealed class AskForCodeSending(IEventPublisher publisher) : IDomainEventHandler<CodeSendingRequested>
{
    public Task HandleAsync(CodeSendingRequested domainEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        var request = domainEvent.RequestId.Value;
        return publisher.PublishAsync(new CodeSendingAsked(request, domainEvent.Channel.ToString()), request.ToString());
    }
}

public sealed class CodeDelivery(
    ICodeStore codes,
    MessageDelivery messages,
    IMessageTexts texts,
    IPersonalData personalData,
    TimeProvider clock)
{
    public async Task SendAsync(Guid requestId, CodeChannel channel, CancellationToken cancellationToken)
    {
        var request = await codes.FindAsync(new CodeRequestId(requestId), cancellationToken);

        if (request?.IsOpen(clock.GetUtcNow()) != true)
        {
            return;
        }

        await messages.SendAsync(
            request.Purpose == CodePurpose.Guardian ? MessageKind.GuardianCode : MessageKind.Code,
            channel,
            request.ContactContent,
            texts.Write(request.Language, FindText(request.Purpose), ("code", personalData.Reveal(request.CodeContent))),
            cancellationToken);
    }

    private static string FindText(CodePurpose purpose) =>
        purpose == CodePurpose.Guardian ? MessageKeys.GuardianCode : MessageKeys.Code;
}
