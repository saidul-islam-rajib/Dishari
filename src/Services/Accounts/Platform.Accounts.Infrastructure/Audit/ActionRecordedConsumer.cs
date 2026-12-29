using Microsoft.EntityFrameworkCore;
using Platform.Access.Contracts.Events;
using Platform.Accounts.Infrastructure.Persistence;
using Platform.Application;

namespace Platform.Accounts.Infrastructure.Audit;

public sealed class ActionRecordedConsumer(AccountsContext context) : IEventConsumer<ActionRecorded>
{
    public async Task HandleAsync(ActionRecorded integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);

        if (await context.AuditRecords.AnyAsync(record => record.Id == integrationEvent.Id, cancellationToken))
        {
            return;
        }

        context.AuditRecords.Add(new AuditRecord(
            integrationEvent.Id,
            integrationEvent.At,
            integrationEvent.By,
            integrationEvent.Action,
            integrationEvent.Target,
            integrationEvent.Reason,
            integrationEvent.Failures));
        await context.SaveChangesAsync(cancellationToken);
    }
}
