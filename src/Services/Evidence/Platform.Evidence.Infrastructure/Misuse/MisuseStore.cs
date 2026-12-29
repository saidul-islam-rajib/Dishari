using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.Extensions.DependencyInjection;
using Platform.Accounts.Contracts.Events;
using Platform.Application;
using Platform.Evidence.Application.Misuse;
using Platform.Evidence.Domain.Misuse;
using Platform.Evidence.Infrastructure.Persistence;

namespace Platform.Evidence.Infrastructure.Misuse;

public sealed class MisuseStore(EvidenceContext context) : IMisuseStore
{
    public Task WaitForTurnAsync(Guid accountId, CancellationToken cancellationToken) =>
        context.Database.ExecuteSqlAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({$"misuse {accountId}"}, 0))", cancellationToken);

    public Task<MisuseStep?> FindAsync(StepId id, CancellationToken cancellationToken) =>
        context.MisuseSteps.SingleOrDefaultAsync(step => step.Id == id, cancellationToken);

    public async Task<IReadOnlyList<MisuseStep>> ListAsync(Guid accountId, CancellationToken cancellationToken) =>
        await context.MisuseSteps.AsNoTracking()
            .Where(step => step.AccountId == accountId)
            .OrderByDescending(step => step.GivenAt)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<MisuseStep>> ListAskedAsync(CancellationToken cancellationToken) =>
        await context.MisuseSteps.AsNoTracking()
            .Where(step => step.AskedAt != null && step.RepliedAt == null && step.LiftedAt == null)
            .OrderBy(step => step.AskedAt)
            .ToListAsync(cancellationToken);

    public Task ForgetAsync(Guid accountId, CancellationToken cancellationToken) =>
        context.MisuseSteps
            .Where(step => step.AccountId == accountId && (step.Kind != StepKind.Block || step.LiftedAt != null))
            .ExecuteDeleteAsync(cancellationToken);

    public void Add(MisuseStep step) => context.MisuseSteps.Add(step);
}

public sealed class BlockedContactConsumer(IServiceScopeFactory scopes) : IEventConsumer<BlockedContactUsed>
{
    public async Task HandleAsync(BlockedContactUsed integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        await using var scope = scopes.CreateAsyncScope();
        var blocks = scope.ServiceProvider.GetRequiredService<CarryBlock>();
        var kept = await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().ExecuteAsync(
            token => blocks.CarryAsync(integrationEvent.PreviousAccountId, integrationEvent.AccountId, token),
            keepChangesOnFailure: false,
            cancellationToken);

        if (!kept.Succeeded)
        {
            throw new InvalidOperationException($"The block of {integrationEvent.PreviousAccountId} was not carried over.");
        }
    }
}

internal sealed class MisuseStepMapping : IEntityTypeConfiguration<MisuseStep>
{
    public void Configure(EntityTypeBuilder<MisuseStep> builder)
    {
        builder.Property(step => step.Kind).HasConversion<string>();
        builder.Property(step => step.Scope).HasConversion<string>();
        builder.Property(step => step.Reason).HasMaxLength(AuditSubject.MaximumReasonLength);
        builder.Property(step => step.LiftReason).HasMaxLength(AuditSubject.MaximumReasonLength);
        builder.Property(step => step.Reply).HasMaxLength(AuditSubject.MaximumReasonLength);
        builder.Property(step => step.Question).HasMaxLength(MisuseStep.LongestQuestion);
        builder.HasIndex(step => step.AskedAt).HasFilter("replied_at IS NULL AND lifted_at IS NULL");
        builder.HasIndex(step => new { step.AccountId, step.GivenAt });
    }
}
