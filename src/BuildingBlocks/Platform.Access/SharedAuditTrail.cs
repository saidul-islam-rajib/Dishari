using Microsoft.Extensions.DependencyInjection;
using Platform.Access.Contracts.Events;
using Platform.Application;
using Platform.Domain;

namespace Platform.Access;

internal sealed class SharedAuditTrail(IEventPublisher publisher, IServiceScopeFactory scopes) : IAuditTrail
{
    public Task AddAsync(AuditRecord record, CancellationToken cancellationToken) => SendAsync(publisher, record);

    public async Task AddSeparatelyAsync(AuditRecord record, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var separate = scope.ServiceProvider.GetRequiredService<IEventPublisher>();
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().ExecuteAsync(
            async _ =>
            {
                await SendAsync(separate, record);
                return Result.Success(Unit.Value);
            },
            keepChangesOnFailure: false,
            cancellationToken);
    }

    private static Task SendAsync(IEventPublisher publisher, AuditRecord record) => publisher.PublishAsync(
        new ActionRecorded(record.Id, record.At, record.By, record.Action, record.Target, record.Reason, record.Failures),
        record.By.ToString());
}
