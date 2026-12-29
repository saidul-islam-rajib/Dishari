using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Platform.Accounts.Application.Audit;
using Platform.Accounts.Infrastructure.Persistence;
using Platform.Application;

namespace Platform.Accounts.Infrastructure.Audit;

internal sealed class AuditTrail(AccountsContext context, IServiceScopeFactory scopes) : IAuditTrail, IAuditReader
{
    public Task AddAsync(AuditRecord record, CancellationToken cancellationToken)
    {
        context.AuditRecords.Add(record);
        return Task.CompletedTask;
    }

    public async Task AddSeparatelyAsync(AuditRecord record, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var separate = scope.ServiceProvider.GetRequiredService<AccountsContext>();
        separate.AuditRecords.Add(record);
        await separate.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AuditRecord>> ListAsync(
        ListAuditRecords filter,
        int size,
        CancellationToken cancellationToken)
    {
        var records = context.AuditRecords.AsNoTracking();
        records = filter.By is { } by ? records.Where(record => record.By == by) : records;
        records = filter.Action is { } action ? records.Where(record => record.Action == action) : records;
        records = filter.Target is { } target ? records.Where(record => record.Target == target) : records;
        records = filter.From is { } from ? records.Where(record => record.At >= from.ToUniversalTime()) : records;
        records = filter.Until is { } until ? records.Where(record => record.At < until.ToUniversalTime()) : records;
        records = filter.Before is { } before ? records.Where(record => record.Id < before) : records;
        return await records.OrderByDescending(record => record.Id).Take(size).ToListAsync(cancellationToken);
    }
}
