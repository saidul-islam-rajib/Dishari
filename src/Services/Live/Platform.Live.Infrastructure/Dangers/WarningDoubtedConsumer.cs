using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.Evidence.Contracts.Events;
using Platform.Live.Application.Dangers;
using Platform.Live.Domain.Dangers;
using Platform.Live.Infrastructure.Persistence;

namespace Platform.Live.Infrastructure.Dangers;

public sealed class WarningDoubtedConsumer(IServiceScopeFactory scopes) : IEventConsumer<WarningDoubted>
{
    public async Task HandleAsync(WarningDoubted integrationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        await using var scope = scopes.CreateAsyncScope();
        var doubts = scope.ServiceProvider.GetRequiredService<DangerDoubts>();
        var kept = await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().ExecuteAsync(
            token => doubts.KeepAsync(
                integrationEvent.HoleId, integrationEvent.DoubtId, integrationEvent.WarnedAt, token),
            keepChangesOnFailure: false,
            cancellationToken);

        if (!kept.Succeeded)
        {
            throw new InvalidOperationException($"The doubt about hole {integrationEvent.HoleId} was not kept.");
        }
    }
}

internal sealed class DoubtStore(LiveContext context) : IDoubtStore
{
    public async Task<DangerDoubt> OpenAsync(DangerId dangerId, Guid doubtId, CancellationToken cancellationToken)
    {
        if (await context.DangerDoubts.FindAsync([dangerId, doubtId], cancellationToken) is not { } doubt)
        {
            doubt = new DangerDoubt(dangerId, doubtId);
            context.DangerDoubts.Add(doubt);
        }

        return doubt;
    }

    public async Task<IReadOnlyList<Danger>> ListDoubtedAsync(
        DateTimeOffset now, int size, CancellationToken cancellationToken) =>
        await context.Dangers.AsNoTracking()
            .Where(danger => danger.State == DangerState.Active
                && (danger.EndsAt == null || danger.EndsAt > now)
                && context.DangerDoubts.Any(
                    doubt => doubt.DangerId == danger.Id && doubt.WarnedAt > danger.ConfirmedAt))
            .OrderBy(danger => danger.ConfirmedAt)
            .Take(size)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, DoubtCount>> CountAsync(
        IReadOnlyCollection<DangerId> dangers, CancellationToken cancellationToken)
    {
        DangerId[] ids = [.. dangers];
        var found = await context.Dangers
            .Where(danger => ids.Contains(danger.Id) && danger.State == DangerState.Active)
            .Join(context.DangerDoubts, danger => danger.Id, doubt => doubt.DangerId, (danger, doubt) => new { danger, doubt })
            .Where(pair => pair.doubt.WarnedAt > pair.danger.ConfirmedAt)
            .GroupBy(pair => pair.danger.Id)
            .Select(group => new { group.Key, Riders = group.Count(), Since = group.Min(pair => pair.doubt.WarnedAt) })
            .ToListAsync(cancellationToken);
        return found.ToDictionary(row => row.Key.Value, row => new DoubtCount(row.Riders, row.Since));
    }
}

internal sealed class DangerDoubtMapping : IEntityTypeConfiguration<DangerDoubt>
{
    public void Configure(EntityTypeBuilder<DangerDoubt> builder)
    {
        builder.HasKey(doubt => new { doubt.DangerId, doubt.DoubtId });
        builder.HasOne<Danger>().WithMany().HasForeignKey(doubt => doubt.DangerId);
    }
}
