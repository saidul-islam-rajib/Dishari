using Platform.Accounts.Application.Codes;
using Platform.Accounts.Contracts.Events;
using Platform.Accounts.Domain.Codes;
using Platform.Application;

namespace Platform.Accounts.Infrastructure.Codes;

public sealed class CodeSendingConsumer(CodeDelivery delivery) : IEventConsumer<CodeSendingAsked>
{
    public Task HandleAsync(CodeSendingAsked integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        return delivery.SendAsync(
            integrationEvent.RequestId,
            Enum.Parse<CodeChannel>(integrationEvent.Channel),
            cancellationToken);
    }
}
