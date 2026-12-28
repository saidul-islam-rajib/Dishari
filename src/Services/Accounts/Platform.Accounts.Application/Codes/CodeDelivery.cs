using Platform.Accounts.Contracts.Events;
using Platform.Accounts.Domain.Codes;
using Platform.Application;

namespace Platform.Accounts.Application.Codes;

public interface ICodeSender
{
    CodeChannel Channel { get; }

    Task SendAsync(string number, string code, string language, CancellationToken cancellationToken);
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
    IEnumerable<ICodeSender> senders,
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

        await senders.Single(sender => sender.Channel == channel).SendAsync(
            personalData.Reveal(request.NumberContent),
            personalData.Reveal(request.CodeContent),
            request.Language,
            cancellationToken);
    }
}
