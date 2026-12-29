using Microsoft.EntityFrameworkCore;
using Npgsql;
using Platform.Application;
using Platform.Domain;
using Wolverine.EntityFrameworkCore;

namespace Platform.Messaging;

internal sealed class OutboxUnitOfWork<TContext>(
    IDbContextOutbox<TContext> outbox,
    DomainEventDispatcher domainEvents,
    IEnumerable<IBeforeCommit> steps) : IUnitOfWork
    where TContext : DbContext
{
    public async Task<Result<TResponse>> ExecuteAsync<TResponse>(
        Func<CancellationToken, Task<Result<TResponse>>> work,
        bool keepChangesOnFailure,
        CancellationToken cancellationToken)
    {
        var context = outbox.DbContext;
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var result = await work(cancellationToken);

        if (!result.Succeeded && !keepChangesOnFailure)
        {
            return result;
        }

        try
        {
            await domainEvents.DispatchAsync(context, cancellationToken);

            foreach (var step in steps)
            {
                await step.PrepareAsync(cancellationToken);
            }

            await outbox.SaveChangesAndFlushMessagesAsync(cancellationToken);
            return result;
        }
        catch (DbUpdateException exception) when (IsChangedMeanwhile(exception))
        {
            return new Error(RequestErrorCodes.ChangedMeanwhile, ErrorKind.Conflict);
        }
    }

    private static bool IsChangedMeanwhile(DbUpdateException exception) =>
        exception is DbUpdateConcurrencyException
        || exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation or PostgresErrorCodes.ForeignKeyViolation,
        };
}
